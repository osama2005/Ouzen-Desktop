"""Verify the Ouzen Desktop v2.0.0 pure-Rust Windows x64 build payload and installer."""
import hashlib
import json
import struct
import sys
from pathlib import Path

EXPECTED_ICON_SIZES = {256, 128, 96, 64, 48, 40, 32, 24, 20, 16}
LEGACY_FORBIDDEN = [
    "Ouzen.Desktop.Core.exe",
    "Ouzen.Desktop.UI.exe",
    "coreclr.dll",
    "Microsoft.WindowsAppRuntime.dll",
]


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest().upper()


def check_patch_lf(root: Path) -> str:
    patch = root / "ThirdParty" / "PecoFence" / "embedded.patch"
    data = patch.read_bytes()
    assert b"\r\n" not in data, "embedded.patch must use pure LF line endings"
    return hashlib.sha256(data).hexdigest().upper()


def check_ico(path: Path) -> None:
    data = path.read_bytes()
    reserved, img_type, count = struct.unpack_from("<HHH", data, 0)
    assert reserved == 0 and img_type == 1, "Invalid ICO header"
    found = set()
    for i in range(count):
        w, h = struct.unpack_from("<BB", data, 6 + i * 16)
        found.add(256 if w == 0 else w)
        assert w == h, f"Non-square icon frame: {w}x{h}"
    assert EXPECTED_ICON_SIZES.issubset(found), f"Missing ICO sizes: {EXPECTED_ICON_SIZES - found}"
    print(f"OK: ICO verified ({len(found)} frames: {sorted(found, reverse=True)})")


def check_pe(exe: Path) -> None:
    import pefile

    pe = pefile.PE(str(exe))
    assert pe.FILE_HEADER.Machine == 0x8664, f"Expected x64 PE, got {hex(pe.FILE_HEADER.Machine)}"
    assert pe.OPTIONAL_HEADER.Subsystem == 2, f"Expected Windows GUI subsystem (2), got {pe.OPTIONAL_HEADER.Subsystem}"

    has_group_icon = False
    manifest_text = b""
    for entry in getattr(pe, "DIRECTORY_ENTRY_RESOURCE", []).entries:
        if entry.id == 14:  # RT_GROUP_ICON
            has_group_icon = True
        if entry.id == 24:  # RT_MANIFEST
            for sub in entry.directory.entries:
                for lang in sub.directory.entries:
                    manifest_text += pe.get_data(lang.data.struct.OffsetToData, lang.data.struct.Size)
    assert has_group_icon, "Missing RT_GROUP_ICON in OuzenDesktop.exe"
    m_str = manifest_text.decode("utf-8", errors="replace")
    assert "PerMonitorV2" in m_str, "Missing PerMonitorV2 in manifest"
    assert 'level="asInvoker"' in m_str, "Missing asInvoker in manifest"
    print(f"OK: PE verified ({exe.name}, x64 GUI, manifest PerMonitorV2/asInvoker, icon present, {exe.stat().st_size:,} bytes)")


def check_organizer_manifest(app_dir: Path, patch_sha: str) -> None:
    org = app_dir / "OrganizerEngine"
    manifest_path = org / "ouzen-engine-manifest.json"
    assert manifest_path.is_file(), "Missing ouzen-engine-manifest.json"
    data = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
    assert data["patch"].upper() == patch_sha, "Organizer manifest patch SHA-256 mismatch"
    for item in data["files"]:
        fp = org / item["name"]
        assert fp.is_file(), f"Missing OrganizerEngine file: {item['name']}"
        actual = sha256_file(fp)
        assert actual == item["sha256"].upper(), f"SHA-256 mismatch for {item['name']}"
    print(f"OK: OrganizerEngine manifest verified ({len(data['files'])} files)")


def check_uninstall_nsh(path: Path) -> None:
    text = path.read_text(encoding="utf-8-sig")
    for line in text.splitlines():
        s = line.strip()
        if not s:
            continue
        assert s.startswith('Delete "$INSTDIR\\') or s.startswith('RMDir "$INSTDIR\\'), f"Unsafe uninstall line: {s}"
    print(f"OK: uninstall.nsh verified ({len(text.splitlines())} safe entries)")


def main() -> None:
    app_dir = Path(sys.argv[1]).resolve(strict=True)
    setup_exe = Path(sys.argv[2]).resolve(strict=True)
    uninstall_nsh = Path(sys.argv[3]).resolve(strict=True)
    root = Path(__file__).resolve().parent.parent

    patch_sha = check_patch_lf(root)
    for forbidden in LEGACY_FORBIDDEN:
        assert not (app_dir / forbidden).exists(), f"Legacy file should not be present: {forbidden}"
    check_ico(app_dir / "Assets" / "Ouzen.ico")
    check_pe(app_dir / "OuzenDesktop.exe")
    check_organizer_manifest(app_dir, patch_sha)
    check_uninstall_nsh(uninstall_nsh)
    assert setup_exe.stat().st_size > 1_000_000, f"Setup exe unexpectedly small: {setup_exe.stat().st_size}"
    print(f"OK: Setup installer verified ({setup_exe.name}, {setup_exe.stat().st_size:,} bytes)")


if __name__ == "__main__":
    main()
