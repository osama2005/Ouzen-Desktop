"""Fail-closed PE VERSIONINFO reader for known Windows release artifacts."""
import re
import struct
import sys
from pathlib import Path


def check(condition, message):
    if not condition:
        raise ValueError(message)


def u(data, fmt, at):
    size = struct.calcsize("<" + fmt)
    check(0 <= at <= len(data) - size, "truncated structure")
    return struct.unpack_from("<" + fmt, data, at)


def align(at):
    return (at + 3) & ~3


def block(data, pos, stop, depth=0):
    check(depth < 8, "VERSIONINFO nesting excessive")
    size, chars, kind = u(data, "HHH", pos)
    end = pos + size
    check(size >= 8 and end <= stop and kind in (0, 1), "invalid VERSIONINFO block")
    term = pos + 6
    while term + 2 <= end and data[term:term + 2] != b"\0\0":
        term += 2
    check(term + 2 <= end, "unterminated VERSIONINFO key")
    key = data[pos + 6:term].decode("utf-16-le")
    val_at = align(term + 2)
    width = chars * (2 if kind else 1)
    # Windres can omit alignment padding at the end of a value-less leaf.
    check(not width or val_at + width <= end, "VERSIONINFO value outside its block")
    value = data[val_at:val_at + width]
    kids = []
    cur = align(val_at + width)
    while cur + 6 <= end and any(data[cur:end]):
        child, childend = block(data, cur, end, depth + 1)
        check(childend > cur, "invalid version child length")
        kids.append(child)
        cur = align(childend)
    if cur < end:
        check(not any(data[cur:end]), "trailing VERSIONINFO data")
    return (key, value, kids), end


def read_pe(data):
    check(data[:2] == b"MZ", "MZ signature absent")
    pe, = u(data, "I", 0x3C)
    check(pe >= 64 and data[pe:pe + 4] == b"PE\0\0", "PE signature absent")
    machine, count = u(data, "HH", pe + 4)
    optsize, = u(data, "H", pe + 20)
    opt = pe + 24
    magic, = u(data, "H", opt)
    check(magic in (0x10B, 0x20B) and 0 < count <= 96, "invalid PE header")
    datadir = 112 if magic == 0x20B else 96
    check(optsize >= datadir + 24, "resource directory not in optional header")
    entries, = u(data, "I", opt + datadir - 4)
    check(entries >= 3, " PE image has no resource directory")
    rrva, rsize = u(data, "II", opt + datadir + 16)
    check(rrva > 0 and rsize >= 16, "resource directory empty")
    sections = [u(data, "IIII", opt + optsize + k * 40 + 8) for k in range(count)]

    def locate(rva, size):
        locations = [raw_at + rva - virtual for _, virtual, rawsize, raw_at in sections
                     if virtual <= rva and size <= rawsize - (rva - virtual)]
        check(len(locations) == 1 and 0 <= locations[0] <= len(data) - size,
              "invalid resource RVA or size")
        return locations[0]

    rb = locate(rrva, rsize)

    def entries_at(ofs):
        check(0 <= ofs <= rsize - 16, "resource table outside directory")
        named, ids = u(data, "HH", rb + ofs + 12)
        n = named + ids
        check(n <= 4096 and ofs + 16 + n * 8 <= rsize, "invalid resource directory length")
        return [u(data, "II", rb + ofs + 16 + k * 8) for k in range(n)]

    def child_dir(table, key):
        found = [x for k, x in table if k == key]
        check(len(found) == 1 and found[0] & 0x80000000, "expected resource subdirectory")
        return entries_at(found[0] & 0x7FFFFFFF)

    versions = child_dir(child_dir(entries_at(0), 16), 1)
    check(0 < len(versions) <= 16, "invalid number of version languages")
    records = []
    for lang, leaf in versions:
        check(lang < 0x10000 and leaf < 0x80000000 and leaf <= rsize - 16,
              "invalid VERSIONINFO language leaf")
        addr, size = u(data, "II", rb + leaf)
        check(52 <= size <= 1048576, "implausible VERSIONINFO size")
        raw = locate(addr, size)
        resource = data[raw:raw + size]
        root, _ = block(resource, 0, len(resource))
        key, val, kids = root
        check(key == "VS_VERSION_INFO" and len(val) == 52, "missing fixed VERSIONINFO")
        fixed = u(val, "13I", 0)
        check(fixed[0] == 0xFEEF04BD, "missing fixed version signature")
        version = (fixed[4] >> 16, fixed[4] & 0xFFFF, fixed[5] >> 16, fixed[5] & 0xFFFF)
        products = {}
        translations = []
        for name, _, child in kids:
            if name == "StringFileInfo":
                for table, _, values in child:
                    check(re.fullmatch("[0-9a-fA-F]{8}", table) is not None, "invalid StringTable key")
                    code = (int(table[:4], 16), int(table[4:], 16))
                    for name, value, _ in values:
                        if name == "ProductVersion":
                            check(code not in products and value.endswith(b"\0\0"),
                                  "duplicate or unterminated ProductVersion")
                            products[code] = value.decode("utf-16-le").rstrip("\0")
            if name == "VarFileInfo":
                for _, value, namekids in child:
                    check(not namekids, "unexpected nested version translations")
                for name, value, _ in child:
                    if name == "Translation":
                        check(bool(value) and len(value) % 4 == 0, "malformed Translation field")
                        translations.extend(u(value, "HH", k) for k in range(0, len(value), 4))
        records.append((version, products, translations))
    return machine, records


def validate(machine, records, expected_machine, expected_version, managed, require_en_translation=False):
    check(machine == expected_machine, f"PE machine was 0x{machine:04x}")
    target = ".".join(str(x) for x in expected_version[:3])
    for fixed, strings, translations in records:
        check(fixed == expected_version, f"fixed ProductVersion was {fixed!r}")
        check(bool(strings), "missing localized ProductVersion string")
        if managed:
            check(all(re.fullmatch(re.escape(target) + r"(?:\+[0-9A-Fa-f]{7,64})?", x) for x in strings.values()),
                  f"localized managed ProductVersion mismatched: {strings!r}")
        else:
            check(all(x == target for x in strings.values()), f"localized ProductVersion mismatched: {strings!r}")
        check(bool(translations) and set(strings) <= set(translations),
              f"localized ProductVersion absent from Translation table: {translations!r}")
        if require_en_translation:
            check((0x0409, 1200) in translations and (0x0409, 1200) in strings,
                  "native localized Unicode ProductVersion translation absent")


def selftest():
    en = (0x0409, 1200)
    target = (1, 5, 0, 0)
    record = [(target, {en: "1.5.0"}, [en])]
    validate(0x8664, record, 0x8664, target, False, True)
    validate(0x8664, [(target, {en: "1.5.0+0123456789abcdef"}, [en])], 0x8664, target, True)

    def rejected(f):
        try:
            f()
        except ValueError:
            return
        raise RuntimeError("a missing, mismatched, or malformed PE fixture passed")

    for machine, r, mode in [
        (0x14C, record, False),
        (0x8664, [((1, 4, 0, 0), {en: "1.5.0"}, [en])], False),
        (0x8664, [(target, {}, [en])], False),
        (0x8664, [(target, {en: "1.5.0"}, [])], False),
        (0x8664, [(target, {en: "1.4.0"}, [en])], False),
        (0x8664, [(target, {en: "1.5.0+bad-tag"}, [en])], True),
        (0x8664, [(target, {en: "1.5.0-preview"}, [en])], True),
    ]:
        rejected(lambda m=machine, rr=r, mm=mode: validate(m, rr, 0x8664, target, mm))
    rejected(lambda: read_pe(b"MZ"))
    print("PE validator fixtures passed: fixed, localized, Translation, machine and malformed-header negative cases")


def main():
    selftest()
    app, installer = map(Path, sys.argv[1:])
    target = (1, 5, 0, 0)
    binaries = [(app / "OuzenDesktop.exe", 0x8664, False, True),
                (app / "Ouzen.Desktop.Core.exe", 0x8664, False, True),
                (app / "Ouzen.Desktop.UI.exe", 0x8664, True, False),
                (installer, 0x14C, False, False)]
    for file, required, managed, native in binaries:
        check(file.is_file() and not file.is_symlink(), f"expected ordinary executable: {file.name}")
        m, records = read_pe(file.read_bytes())
        print(f"{file.name}: machine=0x{m:04x}; actual embedded fixed/localized/Translation={records!r}")
        validate(m, records, required, target, managed, native)


if __name__ == "__main__":
    main()
