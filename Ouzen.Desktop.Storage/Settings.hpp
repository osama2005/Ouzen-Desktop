#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include "AppearanceDefaults.hpp"
namespace ouzen {
inline J readJson(const fs::path &path) {
    try {
        if (!fs::exists(path) || fs::file_size(path) > 4 * 1024 * 1024)
            return {};
        std::ifstream stream(path);
        J v;
        stream >> v;
        return v;
    } catch (...) {
        return {};
    }
}
inline void writeJson(const fs::path &target, const J &contents, bool backup = false) {
    string data = contents.dump();
    if (data.size() > 4 * 1024 * 1024)
        throw std::runtime_error("Settings too large");
    auto tmp = target.wstring() + L".new";
    auto bak = target.wstring() + L".bak";
    HANDLE file =
        CreateFileW(tmp.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (file == INVALID_HANDLE_VALUE)
        throw std::runtime_error("Cannot open settings for writing");
    DWORD count = 0;
    bool ok = WriteFile(file, data.data(), DWORD(data.size()), &count, nullptr) && count == data.size() &&
              FlushFileBuffers(file);
    CloseHandle(file);
    if (!ok)
        throw std::runtime_error("Cannot save settings. Check disk space.");
    if (backup && existsFile(target.wstring()) && !CopyFileW(target.c_str(), bak.c_str(), FALSE))
        throw std::runtime_error("Cannot create backup");
    if (!MoveFileExW(tmp.c_str(), target.c_str(), MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH))
        throw std::runtime_error("Cannot replace settings file");
}
inline J initial() {
    return J{
        {"schema", 1}, {"onboardingPending",true},           {"lang", PRIMARYLANGID(GetUserDefaultUILanguage()) == LANG_ARABIC ? "ar" : "en"},
        {"profile", "desktop"},  {"accent", appearance_defaults::accent},
        {"theme", appearance_defaults::theme}, {"appearance", appearance_defaults::mode},
        {"workspacePalette", appearance_defaults::palette}, {"walls", J::object()},
        {"widgets", J::array()}, {"groups", J::array()},
        {"docks", J::array()},   {"rules", J::array()},
        {"nexus", nexus::defaultConfig()}};
}
inline void loadState() {
    wchar_t file[32768];
    GetModuleFileNameW(nullptr, file, 32768);
    folder = fs::path(file).parent_path();
    PWSTR path = nullptr;
    check(SHGetKnownFolderPath(FOLDERID_LocalAppData, 0, nullptr, &path), "LocalAppData");
    local = fs::path(path) / L"OuzenDesktop";
    CoTaskMemFree(path);
    fs::create_directories(local);
    state = readJson(local / L"settings.json");
    if (!valid(state)) {
        state = readJson(local / L"settings.json.bak");
        if (existsFile((local / L"settings.json").wstring())) {
            safe = true;
            logError("Settings damaged. Recovery mode.");
            MoveFileExW((local / L"settings.json").c_str(), (local / L"settings.damaged").c_str(),
                        MOVEFILE_REPLACE_EXISTING);
        }
        if (!valid(state))
            state = initial();
    }
    // New defaults are adopted in-memory before the first UI state request.
    // Settings persist through the existing atomic commit path; explicit saved
    // appearance, user widgets and all other fields are untouched.
    appearance_defaults::upgradeImplicit(state);
    ar = str(state, "lang") == "ar";
}
inline void saveState() {
    writeJson(local / L"settings.json", state, true);
    ++revision;
}
} // namespace ouzen
