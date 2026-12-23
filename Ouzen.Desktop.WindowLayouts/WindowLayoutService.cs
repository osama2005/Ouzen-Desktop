using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace Ouzen.WindowLayouts;

/// <summary>Explicit, opt-in placement of selected ordinary already-open windows. No launch,
// process termination, elevation, system settings, shell replacement, or monitor switching.</summary>
internal static class WindowLayoutService
{
    internal const int MaxWindows=24, MaxLayouts=12;
    internal sealed record Box(double X,double Y,double Width,double Height);
    internal sealed record Spec(string Executable,string Title,string Monitor,Box Bounds);
    internal sealed record Layout(string Name,string Mode,Spec[] Windows);
    internal sealed record Window(nint Handle,uint Pid,long Started,string Executable,string Title,string Monitor,Rect Bounds,Rect Work);
    internal sealed record Match(Window Live,Spec Saved,Rect Target);
    internal sealed record Undo(Window Identity,Rect Original,Rect Placed);
    internal sealed record Result(int Moved,int Skipped,Undo[] UndoEntries);
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct Rect(int Left,int Top,int Right,int Bottom)
    {
        internal int Width=>Right-Left;
        internal int Height=>Bottom-Top;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct MonitorInfo {
        public int Length;public Rect Monitor,Work;public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Device;
    }
    delegate bool EnumWindow(nint hwnd,nint data);
    delegate bool EnumMonitor(nint monitor,nint hdc,nint bounds,nint data);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindow cb,nint data);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(nint hdc,nint clip,EnumMonitor cb,nint data);
    [DllImport("user32.dll")] static extern bool IsWindow(nint hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] static extern bool IsZoomed(nint hwnd);
    [DllImport("user32.dll")] static extern nint GetWindow(nint hwnd,uint command);
    [DllImport("user32.dll")] static extern nint GetShellWindow();
    [DllImport("user32.dll")] static extern nint GetDesktopWindow();
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern nint GetWindowLongPtr(nint hwnd,int index);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextLengthW(nint hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextW(nint hwnd,StringBuilder text,int count);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint hwnd,out Rect bounds);
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint hwnd,uint mode);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfoW(nint handle,ref MonitorInfo info);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int width,int height,uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint hwnd,uint attribute,out int value,int size);
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool OpenProcessToken(SafeProcessHandle process,uint access,out SafeAccessTokenHandle token);
    [DllImport("advapi32.dll",SetLastError=true)] static extern bool GetTokenInformation(SafeAccessTokenHandle token,int info,out int value,int length,out int returned);
    static readonly StringComparison Cmp=StringComparison.OrdinalIgnoreCase;
    static string? UserSid(){using var identity=WindowsIdentity.GetCurrent();return identity.User?.Value;}
    static bool OrdinaryIdentity(Process p,string sid,int session)
    {
        try{
            if(p.Id==Environment.ProcessId||p.SessionId!=session||!OpenProcessToken(p.SafeHandle,0x0008,out var token))return false;
            using(token){
                using var identity=new WindowsIdentity(token.DangerousGetHandle());
                return string.Equals(identity.User?.Value,sid,Cmp)&&
                    GetTokenInformation(token,20,out int elevated,4,out _)&&elevated==0;
            }
        }catch{return false;}
    }
    static bool EligiblePath(string path)
    {
        if(string.IsNullOrWhiteSpace(path)||path.Length>1024||!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||!path.EndsWith(".exe",Cmp))return false;
        string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string ours=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        // Exclude Windows/system processes and every sibling Ouzen executable, including PecoFence.
        return !IsUnder(path,windows)&&!IsUnder(path,ours);
    }
    static bool IsUnder(string path,string parent)=>!string.IsNullOrWhiteSpace(parent)&&
        path.StartsWith(Path.TrimEndingDirectorySeparator(parent)+Path.DirectorySeparatorChar,Cmp);
    static MonitorInfo? ReadMonitor(nint monitor){
        if(monitor==0)return null;
        var info=new MonitorInfo{Length=Marshal.SizeOf<MonitorInfo>(),Device=""};
        return GetMonitorInfoW(monitor,ref info)&&info.Work.Width>=200&&info.Work.Height>=150?info:null;
    }
    static Window? Inspect(nint hwnd,string sid,int session)
    {
        try{
            if(hwnd==0||hwnd==GetDesktopWindow()||hwnd==GetShellWindow()||!IsWindow(hwnd)||!IsWindowVisible(hwnd)||IsIconic(hwnd)||IsZoomed(hwnd)||GetWindow(hwnd,4)!=0)return null;
            long style=GetWindowLongPtr(hwnd,-16).ToInt64(),ex=GetWindowLongPtr(hwnd,-20).ToInt64();
            if((style&0x40000000)!=0||(ex&(0x80|0x08000000))!=0)return null; // child, tool, noactivate
            if(DwmGetWindowAttribute(hwnd,14,out int cloaked,4)!=0||cloaked!=0)return null;
            int length=GetWindowTextLengthW(hwnd);
            if(length<=0||length>512)return null;
            var title=new StringBuilder(length+1);
            if(GetWindowTextW(hwnd,title,title.Capacity)!=length)return null; // unstable title
            GetWindowThreadProcessId(hwnd,out uint pid);
            if(pid==0)return null;
            using var proc=Process.GetProcessById(checked((int)pid));
            if(!OrdinaryIdentity(proc,sid,session))return null;
            string path=proc.MainModule?.FileName??"";
            if(!EligiblePath(path)||!GetWindowRect(hwnd,out var bounds)||bounds.Width<100||bounds.Height<80)return null;
            var monitor=ReadMonitor(MonitorFromWindow(hwnd,2));if(monitor==null)return null;
            return new(hwnd,pid,proc.StartTime.ToUniversalTime().Ticks,path,title.ToString(),monitor.Value.Device,bounds,monitor.Value.Work);
        }catch{return null;}
    }
    internal static Window[] Discover()
    {
        if(!OperatingSystem.IsWindows())return [];
        string? sid=UserSid();if(sid==null)return [];
        using var current=Process.GetCurrentProcess();
        int session=current.SessionId;
        var list=new List<Window>();int examined=0;
        EnumWindows((handle,_)=>{
            if(++examined>160||list.Count>=80)return false;
            if(Inspect(handle,sid,session) is {} window)list.Add(window);
            return true;
        },0);
        return list.ToArray();
    }
    internal static Box? Normalize(Rect bounds,Rect work)
    {
        if(work.Width<200||work.Height<150||bounds.Width<100||bounds.Height<80||
            bounds.Left<work.Left||bounds.Top<work.Top||bounds.Right>work.Right||bounds.Bottom>work.Bottom)return null;
        return new((double)(bounds.Left-work.Left)/work.Width,(double)(bounds.Top-work.Top)/work.Height,
            (double)bounds.Width/work.Width,(double)bounds.Height/work.Height);
    }
    static bool ValidBox(Box b)=>double.IsFinite(b.X)&&double.IsFinite(b.Y)&&double.IsFinite(b.Width)&&double.IsFinite(b.Height)&&
        b.X>=0&&b.Y>=0&&b.Width>0&&b.Height>0&&b.X+b.Width<=1.000001&&b.Y+b.Height<=1.000001;
    internal static Rect? Denormalize(Box b,Rect work)
    {
        if(!ValidBox(b)||work.Width<200||work.Height<150)return null;
        int width=Math.Clamp((int)Math.Round(b.Width*work.Width),100,work.Width),height=Math.Clamp((int)Math.Round(b.Height*work.Height),80,work.Height);
        int x=Math.Clamp(work.Left+(int)Math.Round(b.X*work.Width),work.Left,work.Right-width);
        int y=Math.Clamp(work.Top+(int)Math.Round(b.Y*work.Height),work.Top,work.Bottom-height);
        return new(x,y,x+width,y+height);
    }
    internal static Layout Create(string name,string mode,IReadOnlyList<Window> explicitlySelected)
    {
        if(string.IsNullOrWhiteSpace(name)||name.Length>64||name.Any(char.IsControl)||
            mode is not ("study" or "work" or "gaming")||explicitlySelected.Count is <1 or >MaxWindows)
            throw new ArgumentException("Invalid workspace name, mode or selection.");
        var list=new List<Spec>();
        foreach(var w in explicitlySelected){
            var box=Normalize(w.Bounds,w.Work)??throw new ArgumentException("Keep selected windows wholly within a monitor work area.");
            if(list.Any(s=>string.Equals(s.Executable,w.Executable,Cmp)&&s.Title==w.Title))
                throw new ArgumentException("Duplicate window titles in the same executable are ambiguous.");
            list.Add(new(w.Executable,w.Title,w.Monitor,box));
        }
        return new(name.Trim(),mode,list.ToArray());
    }
    static bool ValidLayout(Layout? layout)=>layout!=null&&!string.IsNullOrWhiteSpace(layout.Name)&&layout.Name.Length<=64&&
        !layout.Name.Any(char.IsControl)&&(layout.Mode is "study" or "work" or "gaming")&&
        layout.Windows?.Length is >=1 and <=MaxWindows&&layout.Windows.All(w=>w!=null&&!string.IsNullOrWhiteSpace(w.Title)&&w.Title.Length<=512&&
            !string.IsNullOrWhiteSpace(w.Monitor)&&w.Monitor.Length<=32&&w.Bounds!=null&&ValidBox(w.Bounds)&&EligiblePath(w.Executable))&&
        layout.Windows.Select(w=>w.Executable.ToUpperInvariant()+"\0"+w.Title).Distinct(StringComparer.Ordinal).Count()==layout.Windows.Length;
    internal static Layout[] Load(string path)
    {
        try{
            if(!File.Exists(path)||new FileInfo(path).Length>512*1024)return [];
            return (JsonSerializer.Deserialize<Layout[]>(File.ReadAllText(path))??[]).Where(ValidLayout).Take(MaxLayouts).ToArray();
        }catch{return [];}
    }
    internal static void Save(string path,IReadOnlyList<Layout> layouts)
    {
        if(layouts.Count>MaxLayouts||layouts.Any(w=>!ValidLayout(w)))throw new ArgumentException("Invalid workspace data.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                JsonSerializer.Serialize(stream,layouts);stream.Flush(true);
            }
            File.Move(temp,path,true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static Match[] Preview(Layout layout)
    {
        if(!ValidLayout(layout))return [];
        var live=Discover();
        var monitors=new Dictionary<string,Rect>(StringComparer.OrdinalIgnoreCase);
        EnumDisplayMonitors(0,0,(h,_,_,_)=>{if(ReadMonitor(h) is {} info)monitors[info.Device]=info.Work;return true;},0);
        return MatchExisting(layout,live,monitors);
    }
    internal static Match[] MatchExisting(Layout layout,IReadOnlyList<Window> live,IReadOnlyDictionary<string,Rect> monitors)
    {
        var result=new List<Match>();
        foreach(var saved in layout.Windows){
            var found=live.Where(w=>string.Equals(w.Executable,saved.Executable,Cmp)&&string.Equals(w.Title,saved.Title,StringComparison.Ordinal)).ToArray();
            if(found.Length!=1||!monitors.TryGetValue(saved.Monitor,out Rect work)||Denormalize(saved.Bounds,work) is not {} target)continue;
            result.Add(new(found[0],saved,target));
        }
        return result.ToArray();
    }
    static bool Same(Window expected,Window actual)=>expected.Handle==actual.Handle&&expected.Pid==actual.Pid&&expected.Started==actual.Started&&
        string.Equals(expected.Executable,actual.Executable,Cmp)&&expected.Title==actual.Title;
    internal static Result Restore(Layout layout,IReadOnlyList<Match> confirmed)
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException();
        if(confirmed.Count is <1 or >MaxWindows)throw new ArgumentException("No confirmed windows.");
        // Refresh matching and monitor geometry at application time. A changed/ambiguous window is skipped.
        var fresh=Preview(layout);var undo=new List<Undo>();int skipped=0;
        foreach(var wanted in confirmed){
            var candidate=fresh.SingleOrDefault(m=>m.Saved==wanted.Saved&&Same(m.Live,wanted.Live)&&m.Target==wanted.Target);
            if(candidate==null||candidate.Live.Bounds!=wanted.Live.Bounds){skipped++;continue;}
            var expected=candidate.Live;
            if(!TryPlace(expected,candidate.Target,out var placed)){skipped++;continue;}
            undo.Add(new(expected,expected.Bounds,placed));
        }
        return new(undo.Count,skipped,undo.ToArray());
    }
    static bool TryPlace(Window expected,Rect target,out Rect placed)
    {
        placed=default;
        string? sid=UserSid();if(sid==null)return false;
        using var current=Process.GetCurrentProcess();
        var actual=Inspect(expected.Handle,sid,current.SessionId);
        if(actual==null||!Same(expected,actual)||actual.Bounds!=expected.Bounds)return false;
        // Never activate, change z-order, restore maximized/minimized state, or launch a window.
        GetWindowThreadProcessId(actual.Handle,out uint finalPid);
        if(finalPid!=actual.Pid)return false;
        if(!SetWindowPos(actual.Handle,0,target.Left,target.Top,target.Width,target.Height,0x0010|0x0004|0x0200))
            return false; // NOACTIVATE | NOZORDER | NOOWNERZORDER
        if(!GetWindowRect(actual.Handle,out placed))placed=target;
        return true;
    }
    internal static Result UndoLast(IReadOnlyList<Undo> entries)
    {
        var restored=0;int skipped=0;
        var remaining=new List<Undo>();
        foreach(var e in entries.Take(MaxWindows)){
            // Only restore the exact running window if it has not been moved since our placement.
            // Monitor removal, changed work area or display scaling must not send a window off-screen.
            MonitorInfo? work=null;EnumDisplayMonitors(0,0,(h,_,_,_)=>{if(ReadMonitor(h) is {} m&&m.Device==e.Identity.Monitor)work=m;return true;},0);
            if(work!=null&&work.Value.Device==e.Identity.Monitor&&work.Value.Work==e.Identity.Work&&
                Normalize(e.Original,work.Value.Work)!=null&&TryPlace(e.Identity with {Bounds=e.Placed},e.Original,out _))restored++;
            else{skipped++;remaining.Add(e);}
        }
        return new(restored,skipped,remaining.ToArray());
    }
}
