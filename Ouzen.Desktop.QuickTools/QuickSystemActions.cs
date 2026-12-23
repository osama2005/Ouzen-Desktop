using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
namespace Ouzen;

internal static class QuickSystemActions
{
    // Core Audio endpoint volume, not per-app/session volume. COM objects are
    // acquired on each explicit interaction and released before returning.
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    interface IEnum
    {
        [PreserveSig] int EnumAudioEndpoints(int flow,uint mask,out nint devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
    }
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    interface IDevice
    {
        [PreserveSig] int Activate(ref Guid iid,uint clsctx,nint activation,[MarshalAs(UnmanagedType.IUnknown)] out object result);
        [PreserveSig] int OpenPropertyStore(uint access,out nint properties);
        [PreserveSig] int GetId(out nint id);
    }
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    interface IEndpoint
    {
        [PreserveSig] int RegisterControlChangeNotify(nint callback);
        [PreserveSig] int UnregisterControlChangeNotify(nint callback);
        [PreserveSig] int GetChannelCount(out uint channels);
        [PreserveSig] int SetMasterVolumeLevel(float level,nint context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level,nint context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel,float level,nint context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel,float level,nint context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel,out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel,out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,nint context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)]out bool mute);
    }
    private static T? Audio<T>(Func<IEndpoint,string,T?> operation) where T:struct
    {
        object? enumerator=null,device=null,endpoint=null; nint idPtr=0;
        try {
            enumerator=new Enumerator();
            if(((IEnum)enumerator).GetDefaultAudioEndpoint(0,1,out var d)<0)return null;
            device=d;if(d.GetId(out idPtr)<0||idPtr==0)return null;var deviceId=Marshal.PtrToStringUni(idPtr);if(string.IsNullOrEmpty(deviceId))return null;var id=typeof(IEndpoint).GUID;
            if(d.Activate(ref id,23,0,out var e)<0)return null;
            endpoint=e;return operation((IEndpoint)e,deviceId);
        }catch{return null;}
        finally{if(idPtr!=0)Marshal.FreeCoTaskMem(idPtr);foreach(var value in new[]{endpoint,device,enumerator})if(value!=null&&Marshal.IsComObject(value))Marshal.ReleaseComObject(value);}
    }
    internal record struct AudioState(int Percent,bool Muted,string DeviceId);
    public static AudioState? GetAudio()=>Audio<AudioState>((e,id)=>e.GetMasterVolumeLevelScalar(out var v)>=0&&e.GetMute(out var m)>=0?new((int)Math.Round(v*100),m,id):null);
    public static bool ApplyAudio(string expectedDevice,int value,bool mute)=>Audio<bool>((e,id)=>
        string.Equals(expectedDevice,id,StringComparison.Ordinal)&&e.SetMasterVolumeLevelScalar(Math.Clamp(value,0,100)/100f,0)>=0&&e.SetMute(mute,0)>=0)==true;

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct PhysicalMonitor {public nint Handle;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;}
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint hwnd,uint flags);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint monitor,out uint count);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(nint monitor,uint count,[Out] PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint count,PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(nint handle,out uint min,out uint value,out uint max);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(nint handle,uint value);
    // Only unambiguous single physical monitor under the app. Some built-in or
    // virtual displays do not expose DDC/CI and must use Windows Settings.
    public static nint DisplayFor(nint hwnd)=>MonitorFromWindow(hwnd,2);
    static int? Brightness(nint display,int? percent)
    {
        try{
            if(display==0||!GetNumberOfPhysicalMonitorsFromHMONITOR(display,out var n)||n!=1)return null;
            var monitors=new PhysicalMonitor[1];if(!GetPhysicalMonitorsFromHMONITOR(display,n,monitors))return null;
            try{
                var h=monitors[0].Handle;
                if(!GetMonitorBrightness(h,out var min,out var cur,out var max)||max<=min||cur<min||cur>max)return null;
                if(percent is int p){
                    uint next=min+(uint)Math.Round((max-(double)min)*Math.Clamp(p,0,100)/100);
                    if(!SetMonitorBrightness(h,next)||!GetMonitorBrightness(h,out min,out cur,out max)||max<=min||cur<min||cur>max)return null;
                }
                return (int)Math.Round((cur-(double)min)*100/(max-(double)min));
            }finally{DestroyPhysicalMonitors(n,monitors);}
        }catch{return null;}
    }
    public static Task<int?> ReadBrightness(nint display)=>Task.Run(()=>Brightness(display,null));
    public static Task<int?> WriteBrightness(nint display,int value)=>Task.Run(()=>Brightness(display,value));
    public static bool? NetworkAvailable(){try{return NetworkInterface.GetIsNetworkAvailable();}catch{return null;}}

    [DllImport("user32.dll")] static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern nint GetClipboardData(uint format);
    [DllImport("kernel32.dll")] static extern nuint GlobalSize(nint memory);
    [DllImport("kernel32.dll")] static extern nint GlobalLock(nint memory);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(nint memory);
    // Reads only explicitly requested Unicode text, bounded before allocation.
    // No subscription to clipboard updates and no file/URL/secret logging.
    public static string? ReadClipboard(nint hwnd)
    {
        if(!OpenClipboard(hwnd))return null;
        try{
            var h=GetClipboardData(13);if(h==0)return null;
            var size=GlobalSize(h);if(size<2||size>(nuint)((SessionClipboard.MaxChars+1)*2)||size%2!=0)return null;
            var p=GlobalLock(h);if(p==0)return null;
            try{
                var text=Marshal.PtrToStringUni(p,(int)size/2);
                int nul=text?.IndexOf('\0')??-1;
                if(nul<0||nul>SessionClipboard.MaxChars)return null;
                return text![..nul];
            }finally{GlobalUnlock(h);}
        }finally{CloseClipboard();}
    }
}
