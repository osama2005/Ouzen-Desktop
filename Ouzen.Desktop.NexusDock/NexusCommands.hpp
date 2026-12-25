#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include "NexusModel.hpp"

namespace ouzen::nexus {

// Safe, strict allow-list execution of built-in Nexus internal commands.
inline void sendVirtualKey(WORD vk) {
    INPUT inputs[2]{};
    inputs[0].type = INPUT_KEYBOARD;
    inputs[0].ki.wVk = vk;
    inputs[1].type = INPUT_KEYBOARD;
    inputs[1].ki.wVk = vk;
    inputs[1].ki.dwFlags = KEYEVENTF_KEYUP;
    SendInput(2, inputs, sizeof(INPUT));
}

inline void executeCommand(const string &id) {
    if (!isSafeCommand(id))
        return;
    if (id == "lock") {
        LockWorkStation();
    } else if (id == "sleep") {
        // Dynamic load keeps powrprof.dll out of static imports.
        if (HMODULE mod = LoadLibraryExW(L"powrprof.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32)) {
            using SuspendFn = BOOLEAN(WINAPI *)(BOOLEAN, BOOLEAN, BOOLEAN);
            if (auto fn = reinterpret_cast<SuspendFn>(GetProcAddress(mod, "SetSuspendState")))
                fn(FALSE, FALSE, FALSE);
            FreeLibrary(mod);
        }
    } else if (id == "empty_recycle") {
        SHEmptyRecycleBinW(host, nullptr, SHERB_NOCONFIRMATION | SHERB_NOSOUND);
    } else if (id == "monitor_off") {
        PostMessageW(HWND_BROADCAST, WM_SYSCOMMAND, SC_MONITORPOWER, 2);
    } else if (id == "show_desktop") {
        INPUT in[4]{};
        in[0].type = in[1].type = in[2].type = in[3].type = INPUT_KEYBOARD;
        in[0].ki.wVk = VK_LWIN;
        in[1].ki.wVk = 'D';
        in[2].ki.wVk = 'D';
        in[2].ki.dwFlags = KEYEVENTF_KEYUP;
        in[3].ki.wVk = VK_LWIN;
        in[3].ki.dwFlags = KEYEVENTF_KEYUP;
        SendInput(4, in, sizeof(INPUT));
    } else if (id == "task_manager") {
        ShellExecuteW(nullptr, L"open", L"taskmgr.exe", nullptr, nullptr, SW_SHOWNORMAL);
    } else if (id == "win_settings") {
        ShellExecuteW(nullptr, L"open", L"ms-settings:", nullptr, nullptr, SW_SHOWNORMAL);
    } else if (id == "control_panel") {
        ShellExecuteW(nullptr, L"open", L"control.exe", nullptr, nullptr, SW_SHOWNORMAL);
    } else if (id == "screenshot") {
        ShellExecuteW(nullptr, L"open", L"ms-screenclip:", nullptr, nullptr, SW_SHOWNORMAL);
    } else if (id == "explorer") {
        ShellExecuteW(nullptr, L"open", L"explorer.exe", nullptr, nullptr, SW_SHOWNORMAL);
    } else if (id == "vol_mute") {
        sendVirtualKey(VK_VOLUME_MUTE);
    } else if (id == "vol_up") {
        sendVirtualKey(VK_VOLUME_UP);
    } else if (id == "vol_down") {
        sendVirtualKey(VK_VOLUME_DOWN);
    } else if (id == "media_play") {
        sendVirtualKey(VK_MEDIA_PLAY_PAUSE);
    } else if (id == "media_next") {
        sendVirtualKey(VK_MEDIA_NEXT_TRACK);
    } else if (id == "media_prev") {
        sendVirtualKey(VK_MEDIA_PREV_TRACK);
    } else if (id == "open_ouzen") {
        launchUI();
    } else if (id == "nexus_settings") {
        launchUI(L"--full dock");
    }
}

inline const wchar_t *commandLabel(const string &id) {
    if (id == "lock") return tr(L"Lock PC", L"قفل الجهاز");
    if (id == "sleep") return tr(L"Sleep", L"وضع السكون");
    if (id == "empty_recycle") return tr(L"Empty Recycle Bin", L"إفراغ سلة المحذوفات");
    if (id == "monitor_off") return tr(L"Power Off Monitor", L"إطفاء الشاشة");
    if (id == "show_desktop") return tr(L"Show Desktop", L"إظهار سطح المكتب");
    if (id == "task_manager") return tr(L"Task Manager", L"مدير المهام");
    if (id == "win_settings") return tr(L"Windows Settings", L"إعدادات ويندوز");
    if (id == "control_panel") return tr(L"Control Panel", L"لوحة التحكم");
    if (id == "screenshot") return tr(L"Screen Capture", L"لقطة شاشة");
    if (id == "explorer") return tr(L"File Explorer", L"مستكشف الملفات");
    if (id == "vol_mute") return tr(L"Mute Volume", L"كتم الصوت");
    if (id == "vol_up") return tr(L"Volume Up", L"رفع الصوت");
    if (id == "vol_down") return tr(L"Volume Down", L"خفض الصوت");
    if (id == "media_play") return tr(L"Play / Pause", L"تشغيل / إيقاف");
    if (id == "media_next") return tr(L"Next Track", L"المقطع التالي");
    if (id == "media_prev") return tr(L"Previous Track", L"المقطع السابق");
    if (id == "open_ouzen") return tr(L"Open Ouzen", L"فتح أوزن");
    if (id == "nexus_settings") return tr(L"Nexus Settings", L"إعدادات نيكسوس");
    return L"Command";
}

} // namespace ouzen::nexus
