#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include <netioapi.h>
#include <deque>
#include <shellscalingapi.h>
#include "PowerTelemetry.hpp"
#include "AdaptivePerformance.hpp"
namespace ouzen {
inline uint64_t lastUI = 0;
inline std::map<string,std::deque<float>> traces;
inline void remember(const string& name){
    if(!stats.contains(name)||!stats[name].is_number())return;
    auto& series=traces[name];
    if(series.size()>=42)series.pop_front();
    series.push_back(stats[name].get<float>());
}
inline bool want(const string &type) {
    if (policy.hideWidgets || policy.base == "minimal")
        return false;
    for (auto &item : get(state, "widgets"))
        if (str(item, "type") == type && flag(item, "enabled", true) &&
            (str(item, "profile").empty() || str(item, "profile") == policy.profile))
            return true;
    return false;
}
// A cache filled from actual desktop windows on the engine thread. It
// affects periodic telemetry only; editing, workspace policy and explicit
// dashboard requests retain their original behavior.
inline bool metricDemandReady=false;
inline std::set<string> metricDemand;
inline bool metricWant(const string& type){
    if(policy.hideWidgets||policy.base=="minimal")return false;
    return flag(state,"smartPerformance")&&metricDemandReady?metricDemand.count(type)!=0:want(type);
}
inline adaptive_performance::Pressure cpuPressure;
inline std::uint64_t pressureTotal=0,pressureIdle=0,pressureAt=0;
inline std::uint64_t filetimeValue(FILETIME t){return (std::uint64_t(t.dwHighDateTime)<<32)|t.dwLowDateTime;}
inline void samplePressure(){
    if(!flag(state,"adaptiveMotion")){cpuPressure.reset();pressureTotal=pressureIdle=pressureAt=0;ctx.adaptivePressure=false;return;}
    auto now=ticks();
    if(pressureAt&&now>=pressureAt&&now-pressureAt<2000)return;
    FILETIME idle{},kernel{},user{};
    if(GetSystemTimes(&idle,&kernel,&user)){
        auto total=filetimeValue(kernel)+filetimeValue(user),id=filetimeValue(idle);
        if(pressureAt)cpuPressure.observe(now,adaptive_performance::systemUtilization(total,id,pressureTotal,pressureIdle));
        pressureTotal=total;pressureIdle=id;
    }else{cpuPressure.reset();pressureTotal=pressureIdle=0;}
    pressureAt=now;ctx.adaptivePressure=cpuPressure.reduced;
}
inline void environment() {
    samplePressure();
    SYSTEM_POWER_STATUS ps{};
    const bool powerAvailable = GetSystemPowerStatus(&ps) != 0;
    const auto power = powerTelemetry(powerAvailable, ps.ACLineStatus, ps.BatteryFlag,
                                      ps.BatteryLifePercent, ps.BatteryLifeTime);
    // A transient unknown source should not toggle the user's power profile.
    if (power.ac >= 0)
        ctx.battery = power.ac == 0;
    ctx.percent = power.percent;
    ctx.autoBatteryActive=adaptive_performance::batterySaver(flag(state,"autoBatterySaver"),power.ac,power.batteryPresence);
    stats["battery"] = power.percent;
    stats["batteryPresence"] = power.batteryPresence;
    stats["powerSource"] = power.ac;
    stats["seconds"] = power.seconds;
    if (power.ac < 0)
        stats.erase("ac");
    else
        stats["ac"] = power.ac == 1;
    if (power.charging < 0)
        stats.erase("charging");
    else
        stats["charging"] = power.charging == 1;
    SYSTEMTIME time;
    GetLocalTime(&time);
    ctx.minute = time.wHour * 60 + time.wMinute;
    HWND fg = GetForegroundWindow();
    RECT r{};
    wchar_t cls[128] = {};
    GetClassNameW(fg, cls, 128);
    MONITORINFO m{sizeof(m)};
    GetMonitorInfoW(MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST), &m);
    ctx.full = fg && fg != GetShellWindow() && wcscmp(cls, L"WorkerW") && wcscmp(cls, L"Progman") &&
               wcscmp(cls, L"Shell_TrayWnd") && !IsIconic(fg) && GetWindowRect(fg, &r) &&
               r.left <= m.rcMonitor.left && r.top <= m.rcMonitor.top && r.right >= m.rcMonitor.right &&
               r.bottom >= m.rcMonitor.bottom;
    QUERY_USER_NOTIFICATION_STATE n{};
    ctx.game = SUCCEEDED(SHQueryUserNotificationState(&n)) && n == QUNS_RUNNING_D3D_FULL_SCREEN;
    ctx.apps.clear();
    if (flag(state, "automatic", true))
        for (auto &rule : get(state, "rules"))
            if (str(rule, "trigger") == "app" && flag(rule, "enabled", true)) {
                auto snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
                PROCESSENTRY32W p{sizeof(p)};
                if (snap != INVALID_HANDLE_VALUE) {
                    if (Process32FirstW(snap, &p))
                        do {
                            ctx.apps.insert(lower(utf(p.szExeFile)));
                        } while (Process32NextW(snap, &p));
                    CloseHandle(snap);
                }
                break;
            }
}
inline double gib(uint64_t n) {
    return round(n / 107374182.4) / 10;
}
struct Metrics {
    uint64_t last = 0, idle = 0, total = 0, in = 0, out = 0, lastInfo = 0, networkTime = 0;
    bool sampledDetails = false;
    std::uint64_t processAt=0,processTime=0;
    std::set<uint64_t> networkInterfaces;
    PDH_HQUERY query{};
    PDH_HCOUNTER gpu{}, read{}, write{};
    void close() {
        if (query)
            PdhCloseQuery(query);
        query = nullptr;
        gpu = read = write = nullptr;
    }
    void hardware() {
        SYSTEM_INFO i{};
        GetNativeSystemInfo(&i);
        stats["threads"] = i.dwNumberOfProcessors;
        DWORD length = 0;
        GetLogicalProcessorInformationEx(RelationProcessorCore, nullptr, &length);
        vector<BYTE> proc(length);
        int cores = 0;
        if (length && GetLogicalProcessorInformationEx(
                          RelationProcessorCore, (PSYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX)proc.data(), &length)) {
            for (DWORD k = 0; k < length;) {
                auto p = (PSYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX)&proc[k];
                if (!p->Size)
                    break;
                k += p->Size;
                cores++;
            }
            stats["cores"] = cores;
        }
        wchar_t cpu[512]{};
        DWORD sz = sizeof(cpu);
        const wchar_t *key = L"HARDWARE\\DESCRIPTION\\System\\CentralProcessor\\0";
        if (!RegGetValueW(HKEY_LOCAL_MACHINE, key, L"ProcessorNameString", RRF_RT_REG_SZ, nullptr, cpu, &sz))
            stats["cpuName"] = utf(cpu);
        DWORD mhz;
        sz = 4;
        if (!RegGetValueW(HKEY_LOCAL_MACHINE, key, L"~MHz", RRF_RT_REG_DWORD, nullptr, &mhz, &sz))
            stats["mhz"] = mhz;
        ComPtr<IDXGIFactory1> f;
        ComPtr<IDXGIAdapter1> a;
        if (good(CreateDXGIFactory1(IID_PPV_ARGS(&f))) && good(f->EnumAdapters1(0, &a))) {
            DXGI_ADAPTER_DESC1 d{};
            if (good(a->GetDesc1(&d))) {
                stats["gpuName"] = utf(d.Description);
                stats["vram"] = gib(d.DedicatedVideoMemory);
            }
        }
    }
    void collect(bool detail) {
        auto now = ticks();
        if (last && now - last < 500 && (!detail || sampledDetails))
            return;
        if ((detail || metricWant("storage")) &&
            (!lastInfo || now - lastInfo > 30000 || (detail && !stats.contains("threads")))) {
            if (detail && !stats.contains("threads"))
                hardware();
            lastInfo = now;
            J drives = J::array();
            DWORD mask = GetLogicalDrives();
            for (int i = 0; i < 26; i++)
                if (mask & (1u << i)) {
                    wstring path = L"A:\\";
                    path[0] += i;
                    auto kind = GetDriveTypeW(path.c_str());
                    ULARGE_INTEGER bytes{}, free{};
                    if ((kind == DRIVE_FIXED || kind == DRIVE_REMOVABLE) &&
                        GetDiskFreeSpaceExW(path.c_str(), nullptr, &bytes, &free))
                        drives.push_back(
                            {{"drive", utf(path)}, {"free", gib(free.QuadPart)}, {"size", gib(bytes.QuadPart)}});
                }
            stats["drives"] = drives;
        }
        FILETIME I, K, U;
        auto cv = [](FILETIME t) { return (uint64_t(t.dwHighDateTime) << 32) | t.dwLowDateTime; };
        if (GetSystemTimes(&I, &K, &U)) {
            auto t = cv(K) + cv(U), i = cv(I);
            if (total && t > total)
                stats["cpu"] = std::clamp(int(round(100. - 100. * (i - idle) / (t - total))), 0, 100);
            total = t;
            idle = i;
        }
        MEMORYSTATUSEX mem{sizeof(mem)};
        if (GlobalMemoryStatusEx(&mem)) {
            stats["ram"] = mem.dwMemoryLoad;
            stats["total"] = gib(mem.ullTotalPhys);
            stats["free"] = gib(mem.ullAvailPhys);
            stats["used"] = gib(mem.ullTotalPhys - mem.ullAvailPhys);
        }
        PROCESS_MEMORY_COUNTERS pm{sizeof(pm)};
        if (GetProcessMemoryInfo(GetCurrentProcess(), &pm, sizeof(pm)))
            stats["engineMB"] = pm.WorkingSetSize / 1048576;
        else stats.erase("engineMB");
        FILETIME created{},exited{},processKernel{},processUser{};
        if(GetProcessTimes(GetCurrentProcess(),&created,&exited,&processKernel,&processUser)){
            const auto consumed=filetimeValue(processKernel)+filetimeValue(processUser);
            if(processAt&&now>processAt&&consumed>=processTime){
                const auto percent=adaptive_performance::processCpu((now-processAt)*10000,consumed-processTime,GetActiveProcessorCount(ALL_PROCESSOR_GROUPS));
                if(percent>=0)stats["engineCpu"]=percent;else stats.erase("engineCpu");
            }else stats.erase("engineCpu");
            processTime=consumed;processAt=now;
        }else{stats.erase("engineCpu");processAt=processTime=0;}
        stats["adaptivePressure"]=ctx.adaptivePressure;
        stats["autoBatteryActive"]=ctx.autoBatteryActive;
        stats["uptime"] = now / 1000;
        if (detail || metricWant("network") || metricWant("stream") || metricWant("ref_net_grid")) {
            MIB_IF_TABLE2 *table = nullptr;
            bool networkAvailable=false;
            if (!GetIfTable2(&table) && table) {
                uint64_t rx = 0, tx = 0;
                string adapter;
                std::set<uint64_t> interfaces;
                bool overflow=false;
                for (unsigned i = 0; i < table->NumEntries; i++) {
                    auto &row = table->Table[i];
                    if (row.OperStatus != IfOperStatusUp || row.Type == IF_TYPE_SOFTWARE_LOOPBACK ||
                        row.Type == IF_TYPE_TUNNEL || !row.InterfaceAndOperStatusFlags.HardwareInterface)
                        continue;
                    if(!interfaces.insert(row.InterfaceLuid.Value).second)continue;
                    if(UINT64_MAX-rx<row.InOctets||UINT64_MAX-tx<row.OutOctets){overflow=true;break;}
                    rx += row.InOctets;
                    tx += row.OutOctets;
                    if (adapter.size())adapter += " + ";
                    adapter += utf(row.Alias);
                }
                FreeMibTable(table);
                networkAvailable=!interfaces.empty()&&!overflow;
                if(networkAvailable){
                    stats["adapter"] = adapter;
                    if (networkTime && now > networkTime && interfaces==networkInterfaces &&
                        rx >= in && tx >= out && stats.contains("rx")) {
                        double elapsed=double(now-networkTime)/1000.;
                        stats["down"] = double(rx-in)/elapsed;
                        stats["up"] = double(tx-out)/elapsed;
                    } else {
                        stats.erase("up");
                        stats.erase("down");
                    }
                    stats["rx"] = rx;stats["tx"] = tx;
                    in = rx;out = tx;networkTime = now;
                    networkInterfaces=std::move(interfaces);
                }
            }
            if(!networkAvailable){
                for(auto key:{"adapter","rx","tx","down","up"})stats.erase(key);
                networkInterfaces.clear();networkTime=0;in=out=0;
            }
        }
        if (detail || metricWant("rings") || metricWant("instrument") || metricWant("soft_resource_dial") || metricWant("gpu") || metricWant("disk")) {
            if (!query && PdhOpenQueryW(nullptr, 0, &query) == ERROR_SUCCESS) {
                PdhAddEnglishCounterW(query, L"\\GPU Engine(*)\\Utilization Percentage", 0, &gpu);
                PdhAddEnglishCounterW(query, L"\\PhysicalDisk(_Total)\\Disk Read Bytes/sec", 0, &read);
                PdhAddEnglishCounterW(query, L"\\PhysicalDisk(_Total)\\Disk Write Bytes/sec", 0, &write);
            }
            stats.erase("gpu");
            stats.erase("read");
            stats.erase("write");
            if (query && PdhCollectQueryData(query) == ERROR_SUCCESS) {
                for (auto &[key, counter] : std::map<string, PDH_HCOUNTER>{{"read", read}, {"write", write}}) {
                    PDH_FMT_COUNTERVALUE v{};
                    if (counter && !PdhGetFormattedCounterValue(counter, PDH_FMT_DOUBLE, nullptr, &v) &&
                        v.CStatus <= 1)
                        stats[key] = (uint64_t)std::max(0., v.doubleValue);
                }
                DWORD size = 0, count = 0;
                if (gpu) {
                    PdhGetFormattedCounterArrayW(gpu, PDH_FMT_DOUBLE, &size, &count, nullptr);
                    if (size && size < 8 * 1024 * 1024) {
                        vector<BYTE> buf(size);
                        auto items = (PPDH_FMT_COUNTERVALUE_ITEM_W)buf.data();
                        if (!PdhGetFormattedCounterArrayW(gpu, PDH_FMT_DOUBLE, &size, &count, items)) {
                            std::map<wstring, double> engines;
                            double peak = -1;
                            for (DWORD k = 0; k < count; k++) {
                                auto &item = items[k];
                                if (item.FmtValue.CStatus > 1)
                                    continue;
                                wstring key = item.szName;
                                auto p = key.find(L"luid_");
                                if (p == wstring::npos)
                                    continue;
                                peak = std::max(peak, engines[key.substr(p)] += item.FmtValue.doubleValue);
                            }
                            if (peak >= 0)
                                stats["gpu"] = std::min(100, int(round(peak)));
                        }
                    }
                }
            }
        } else
            close();
        if(now-last>15000)traces.clear();
        if(detail||metricWant("trace")||metricWant("terminaltrace")||metricWant("ref_island_cpu")){remember("cpu");remember("ram");}
        if(detail||metricWant("stream")||metricWant("ref_net_grid")){remember("up");remember("down");}
        last = now;
        sampledDetails = detail;
    }
};
inline Metrics metrics;
} // namespace ouzen
