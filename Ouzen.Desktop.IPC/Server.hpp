#pragma once
#include "Identity.hpp"
#include <future>
#include <mutex>
namespace ouzen::ipc {
inline HANDLE stop = CreateEventW(nullptr, TRUE, FALSE, nullptr);
inline std::thread worker;
struct Work {
    J request;
    std::promise<string> reply;
};
inline std::mutex gate;
inline std::shared_ptr<Work> pending;
inline void dispatch(std::function<J(const J &)> fn) {
    std::shared_ptr<Work> item;
    {
        std::lock_guard l(gate);
        item = std::move(pending);
    }
    if (!item)
        return;
    try {
        item->reply.set_value(fn(item->request).dump());
    } catch (const std::exception &e) {
        logError(e.what());
        item->reply.set_value(J{{"error", e.what()}}.dump());
    }
}
inline bool waitIO(HANDLE pipe, OVERLAPPED &o, DWORD &bytes, DWORD timeout) {
    HANDLE events[] = {stop, o.hEvent};
    if (WaitForMultipleObjects(2, events, FALSE, timeout) != WAIT_OBJECT_0 + 1) {
        CancelIoEx(pipe, &o);
        GetOverlappedResult(pipe, &o, &bytes, TRUE);
        return false;
    }
    return GetOverlappedResult(pipe, &o, &bytes, FALSE);
}
inline bool transfer(HANDLE pipe, OVERLAPPED &o, void *data, DWORD size, bool write) {
    auto p = static_cast<char *>(data);
    while (size) {
        DWORD n = 0;
        ResetEvent(o.hEvent);
        BOOL done = write ? WriteFile(pipe, p, size, &n, &o) : ReadFile(pipe, p, size, &n, &o);
        if (!done && (GetLastError() != ERROR_IO_PENDING || !waitIO(pipe, o, n, 3000)))
            return false;
        if (!n || n > size)
            return false;
        p += n;
        size -= n;
    }
    return true;
}
inline bool authorized(HANDLE pipe) {
    ULONG pid = 0;
    if (!GetNamedPipeClientProcessId(pipe, &pid))
        return false;
    return peer(pid, L"Ouzen.Desktop.UI.exe") || peer(pid, L"OuzenDesktop.exe");
}
inline void process(HANDLE pipe, OVERLAPPED &o) {
    if (!authorized(pipe))
        return;
    DWORD size = 0;
    if (!transfer(pipe, o, &size, 4, false) || !size || size > 4 * 1024 * 1024)
        return;
    string data(size, '\0');
    if (!transfer(pipe, o, data.data(), size, false))
        return;
    auto item = std::make_shared<Work>();
    item->request = J::parse(data, nullptr, false);
    if (!item->request.is_object())
        return;
    auto f = item->reply.get_future();
    {
        std::lock_guard l(gate);
        if (pending)
            return;
        pending = item;
    }
    PostMessageW(host, CmdMsg, 0, 0);
    for (int i = 0; i < 300; i++) {
        if (WaitForSingleObject(stop, 0) == WAIT_OBJECT_0)
            return;
        if (f.wait_for(std::chrono::milliseconds(50)) == std::future_status::ready) {
            auto reply = f.get();
            size = DWORD(reply.size());
            if (transfer(pipe, o, &size, 4, true) && transfer(pipe, o, reply.data(), size, true)) {
                BYTE ack = 0;
                transfer(pipe, o, &ack, 1, false);
            }
            if (str(item->request, "cmd") == "exit")
                PostMessageW(host, WM_CLOSE, 0, 0);
            return;
        }
    }
}
inline void start() {
    PSECURITY_DESCRIPTOR sd = nullptr;
    auto security = L"D:P(A;;GA;;;" + sid() + L")";
    if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(security.c_str(), SDDL_REVISION_1, &sd, nullptr))
        throw std::runtime_error("Pipe ACL");
    SECURITY_ATTRIBUTES sa{sizeof(sa), sd, FALSE};
    HANDLE pipe = CreateNamedPipeW((L"\\\\.\\pipe\\" + name()).c_str(),
                                   PIPE_ACCESS_DUPLEX | FILE_FLAG_OVERLAPPED | FILE_FLAG_FIRST_PIPE_INSTANCE,
                                   PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_REJECT_REMOTE_CLIENTS, 1, 65536,
                                   65536, 3000, &sa);
    LocalFree(sd);
    if (pipe == INVALID_HANDLE_VALUE)
        throw std::runtime_error("Local IPC unavailable");
    worker = std::thread([pipe] {
        OVERLAPPED o{};
        o.hEvent = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        while (WaitForSingleObject(stop, 0) != WAIT_OBJECT_0) {
            DWORD n = 0;
            ResetEvent(o.hEvent);
            BOOL yes = ConnectNamedPipe(pipe, &o);
            auto err = GetLastError();
            if (yes || err == ERROR_PIPE_CONNECTED || (err == ERROR_IO_PENDING && waitIO(pipe, o, n, INFINITE))) {
                try {
                    process(pipe, o);
                } catch (...) {
                }
            }
            DisconnectNamedPipe(pipe);
        }
        CloseHandle(o.hEvent);
        CloseHandle(pipe);
    });
}
inline void finish() {
    SetEvent(stop);
    if (worker.joinable())
        worker.join();
    CloseHandle(stop);
}
} // namespace ouzen::ipc
