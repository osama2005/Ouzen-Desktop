#pragma once
#include "../Ouzen.Desktop.Storage/Settings.hpp"
namespace ouzen::shell {
// Modify the selected shortcut only. Save the icon property without replacing its target.
inline void shortcut(const J &input) {
    string link = str(input, "link"), icon = str(input, "icon");
    bool restore = flag(input, "restore");
    if (!localPath(link) || extension(link) != ".lnk" || !existsFile(ws(link)))
        throw std::runtime_error("Choose a local .lnk");
    auto attrs = GetFileAttributesW(ws(link).c_str());
    if (attrs & FILE_ATTRIBUTE_REPARSE_POINT)
        throw std::runtime_error("Reparse point");
    auto file = local / L"original-shortcuts.json";
    auto old = readJson(file);
    if (!old.is_object()) {
        if (existsFile(file.wstring()))
            throw std::runtime_error("Shortcut backup is damaged");
        old = J::object();
    }
    ComPtr<IShellLinkW> item;
    ComPtr<IPersistFile> io;
    check(CoCreateInstance(CLSID_ShellLink, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&item)),
          "Windows shortcut");
    check(item.As(&io), "Shortcut file");
    check(io->Load(ws(link).c_str(), STGM_READWRITE), "Read shortcut");
    int index = 0;
    auto key = lower(link);
    if (restore) {
        if (!old.contains(key))
            throw std::runtime_error("Original icon not found");
        icon = str(old[key], "icon");
        index = num(old[key], "index", 0, INT_MIN, INT_MAX);
    } else {
        if (!localPath(icon) || extension(icon) != ".ico" || !existsFile(ws(icon)))
            throw std::runtime_error("Choose a local .ico");
        if (!old.contains(key)) {
            wchar_t path[32768]{};
            int prev = 0;
            check(item->GetIconLocation(path, 32768, &prev), "Read original icon");
            old[key] = J{{"link", link}, {"icon", utf(path)}, {"index", prev}};
            writeJson(file, old);
        }
    }
    check(item->SetIconLocation(ws(icon).c_str(), index), "Shortcut icon");
    check(io->Save(ws(link).c_str(), TRUE), "Save shortcut");
    if (restore) {
        old.erase(key);
        writeJson(file, old);
    }
    SHChangeNotify(SHCNE_UPDATEITEM, SHCNF_PATHW, ws(link).c_str(), nullptr);
}
} // namespace ouzen::shell
