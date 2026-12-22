#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
namespace ouzen::ipc {
inline wstring sid() {
    HANDLE token;
    if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &token))
        throw std::runtime_error("User token");
    DWORD n = 0;
    GetTokenInformation(token, TokenUser, nullptr, 0, &n);
    vector<BYTE> buf(n);
    BOOL ok = GetTokenInformation(token, TokenUser, buf.data(), n, &n);
    CloseHandle(token);
    LPWSTR raw;
    if (!ok || !ConvertSidToStringSidW(reinterpret_cast<TOKEN_USER *>(buf.data())->User.Sid, &raw))
        throw std::runtime_error("SID");
    wstring id(raw);
    LocalFree(raw);
    return id;
}
inline wstring name() {
    DWORD session = 0;
    ProcessIdToSessionId(GetCurrentProcessId(), &session);
    return L"Ouzen.Desktop.1." + sid() + L"." + to_wstring(session);
}
inline bool peer(ULONG pid, const wchar_t *exe) {
    HANDLE proc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
    if (!proc)
        return false;
    wchar_t name[32768];
    DWORD n = 32768;
    BOOL ok = QueryFullProcessImageNameW(proc, 0, name, &n);
    CloseHandle(proc);
    return ok && !_wcsicmp(name, (folder / exe).c_str());
}
} // namespace ouzen::ipc
