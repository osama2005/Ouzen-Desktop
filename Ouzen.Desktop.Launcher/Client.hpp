#pragma once
#include "../Ouzen.Desktop.IPC/Identity.hpp"
#include <mutex>
namespace ouzen::quick {
struct Handle {
    HANDLE h = nullptr;
    Handle() = default;
    explicit Handle(HANDLE v) : h(v) {}
    Handle(const Handle &) = delete;
    void reset(HANDLE v = nullptr) {
        if (h && h != INVALID_HANDLE_VALUE)
            CloseHandle(h);
        h = v;
    }
    ~Handle() {
        reset();
    }
};
inline std::mutex fileGuard;
inline void record(const string &message) noexcept {
    try {
        std::lock_guard g(fileGuard);
        if (local.empty())
            return;
        auto file = local / L"startup.log";
        std::error_code ec;
        if (fs::file_size(file, ec) > 256000 && !ec)
            MoveFileExW(file.c_str(), (local / L"startup.old.log").c_str(), MOVEFILE_REPLACE_EXISTING);
        SYSTEMTIME t;
        GetLocalTime(&t);
        char date[64];
        snprintf(date, sizeof(date), "%04d-%02d-%02d %02d:%02d:%02d  ", t.wYear, t.wMonth, t.wDay, t.wHour,
                 t.wMinute, t.wSecond);
        std::ofstream(file, std::ios::app) << date << message << "\n";
    } catch (...) {
    }
}
inline string code(DWORD n) {
    char s[24];
    snprintf(s, sizeof(s), "0x%08lX", n);
    return s;
}
inline void startProcess(const wchar_t *exe, const wstring &args, Handle &child) {
    auto path = folder / exe;
    wstring cmd = L"\"" + path.wstring() + L"\" " + args;
    PROCESS_INFORMATION pi{};
    STARTUPINFOW si{sizeof(si)};
    if (!CreateProcessW(path.c_str(), cmd.data(), nullptr, nullptr, FALSE, 0, nullptr, folder.c_str(), &si, &pi)) {
        auto err = GetLastError();
        throw std::runtime_error(utf(exe) + " " + code(err));
    }
    CloseHandle(pi.hThread);
    child.reset(pi.hProcess);
    record(utf(exe) + " launched, pid " + to_string(pi.dwProcessId));
}
inline void transfer(HANDLE p, void *data, DWORD count, bool write) {
    auto b = static_cast<char *>(data);
    Handle event(CreateEventW(nullptr, TRUE, FALSE, nullptr));
    if (!event.h)
        throw std::runtime_error("IPC event");
    while (count) {
        OVERLAPPED ov{};
        ov.hEvent = event.h;
        ResetEvent(event.h);
        DWORD done = 0;
        BOOL ok = write ? WriteFile(p, b, count, &done, &ov) : ReadFile(p, b, count, &done, &ov);
        if (!ok && GetLastError() == ERROR_IO_PENDING) {
            if (WaitForSingleObject(event.h, 15000) != WAIT_OBJECT_0) {
                CancelIoEx(p, &ov);
                GetOverlappedResult(p, &ov, &done, TRUE);
                throw std::runtime_error("IPC timeout");
            }
            ok = GetOverlappedResult(p, &ov, &done, FALSE);
        }
        if (!ok || !done || done > count)
            throw std::runtime_error("IPC transfer " + code(GetLastError()));
        count -= done;
        b += done;
    }
}
// All connection retries and disk-backed saves are off the window thread.
inline J ask(const J &request, bool launch = false) {
    auto pipe = L"\\\\.\\pipe\\" + ipc::name();
    const auto until = ticks() + (launch ? 15000 : 3000);
    Handle engine, channel;
    for (;;) {
        channel.reset(CreateFileW(pipe.c_str(), GENERIC_READ | GENERIC_WRITE, 0, nullptr, OPEN_EXISTING,
                                  FILE_FLAG_OVERLAPPED | SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION,
                                  nullptr));
        if (channel.h != INVALID_HANDLE_VALUE)
            break;
        DWORD error = GetLastError();
        if (error != ERROR_FILE_NOT_FOUND && error != ERROR_PIPE_BUSY)
            throw std::runtime_error("Pipe " + code(error));
        if (ticks() >= until)
            throw std::runtime_error("Engine timeout");
        if (launch && error == ERROR_FILE_NOT_FOUND && !engine.h)
            startProcess(L"Ouzen.Desktop.Core.exe", L"--background", engine);
        if (engine.h && WaitForSingleObject(engine.h, 0) == WAIT_OBJECT_0) {
            DWORD result = 0;
            GetExitCodeProcess(engine.h, &result);
            if (result)
                throw std::runtime_error("Engine exit " + code(result));
        }
        if (error == ERROR_PIPE_BUSY)
            WaitNamedPipeW(pipe.c_str(), 120);
        else
            Sleep(70);
    }
    ULONG pid;
    if (!GetNamedPipeServerProcessId(channel.h, &pid) || !ipc::peer(pid, L"Ouzen.Desktop.Core.exe"))
        throw std::runtime_error("Unexpected engine. Exit the other installation first.");
    string data = request.dump();
    if (data.size() > 4194304)
        throw std::runtime_error("Settings too large");
    DWORD n = (DWORD)data.size();
    transfer(channel.h, &n, 4, true);
    transfer(channel.h, data.data(), n, true);
    transfer(channel.h, &n, 4, false);
    if (!n || n > 8388608)
        throw std::runtime_error("Invalid response");
    data.resize(n);
    transfer(channel.h, data.data(), n, false);
    BYTE ack = 1;
    transfer(channel.h, &ack, 1, true);
    auto result = J::parse(data);
    if (result.contains("error"))
        throw std::runtime_error(str(result, "error"));
    return result;
}
} // namespace ouzen::quick
