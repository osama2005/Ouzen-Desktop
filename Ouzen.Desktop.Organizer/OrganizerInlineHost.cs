using Microsoft.UI.Xaml.Automation;
using System.Runtime.InteropServices;

namespace Ouzen;

internal sealed partial class MainWindow
{
    // This real Win32 child reserves the Organizer page's native rendering
    // area. The licensed engine creates its WebView2 host as a WS_CHILD of
    // this window, from creation (never a detached top-level overlay).
    const string InlineHostName="OuzenDesktop.Organizer.InlineHost";
    const string InlineSettingsClass="OuzenDesktop.Organizer.InlineSettings";
    const string InlineSmartClass="OuzenDesktop.Organizer.InlineSmartEditor";
    const uint ChildStyle=0x40000000,ClipChildren=0x02000000,ClipSiblings=0x04000000;
    const uint NoActivate=0x0010,NoZOrder=0x0004,ShowPos=0x0040,AsyncPos=0x4000;
    [StructLayout(LayoutKind.Sequential)] struct InlineRect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll",EntryPoint="CreateWindowExW",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern nint InlineCreate(uint ex,string cls,string title,uint style,int x,int y,int w,int h,nint parent,nint menu,nint instance,nint param);
    [DllImport("user32.dll",EntryPoint="FindWindowExW",CharSet=CharSet.Unicode)]
    static extern nint InlineFind(nint parent,nint after,string cls,string? title);
    [DllImport("user32.dll",EntryPoint="GetWindowThreadProcessId")]
    static extern uint InlinePid(nint window,out uint pid);
    [DllImport("user32.dll",EntryPoint="IsWindow")] static extern bool InlineIsWindow(nint h);
    [DllImport("user32.dll",EntryPoint="IsWindowVisible")] static extern bool InlineVisible(nint h);
    [DllImport("user32.dll",EntryPoint="GetClientRect")] static extern bool InlineClient(nint h,out InlineRect r);
    [DllImport("user32.dll",EntryPoint="SetWindowPos",SetLastError=true)]
    static extern bool InlinePosition(nint h,nint after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll",EntryPoint="ShowWindow")] static extern bool InlineShow(nint h,int command);
    [DllImport("user32.dll",EntryPoint="DestroyWindow")] static extern bool InlineDestroy(nint h);
    [DllImport("user32.dll",EntryPoint="PostMessageW")] static extern bool InlinePost(nint h,uint message,nuint w,nint l);

    readonly DispatcherTimer organizerInlineTimer=new(){Interval=TimeSpan.FromMilliseconds(110)};
    Grid? organizerInlineSlot;
    TextBlock? organizerInlineStatus;
    nint organizerInlineHost;
    bool organizerInlineShown,organizerInlineRequested,organizerInlineRequesting,organizerInlineClosing;
    uint organizerInlineEngine;
    DateTime organizerInlineRequestAt;
    (int x,int y,int w,int h) organizerInlineHostBounds;
    readonly Dictionary<nint,(int x,int y,int w,int h)> organizerInlineChildBounds=new();

    void InitializeOrganizerInline()
    {
        organizerInlineTimer.Tick+=(_,_)=>LayoutOrganizerInline();
    }
    void AddOrganizerInline()
    {
        var slot=new Grid{Height=Math.Clamp(scroll.ActualHeight-100,400,760),
            Background=Brush(surface),MinWidth=0,HorizontalAlignment=HorizontalAlignment.Stretch};
        AutomationProperties.SetAutomationId(slot,"Ouzen.Organizer.InlineHost");
        AutomationProperties.SetName(slot,L("Integrated desktop organization settings","إعدادات تنظيم سطح المكتب المدمجة"));
        var status=Txt(L("Preparing integrated organizer settings…","جارٍ تجهيز إعدادات تنظيم سطح المكتب المدمجة…"),14,false,muted,true);
        status.HorizontalAlignment=HorizontalAlignment.Center;status.VerticalAlignment=VerticalAlignment.Center;
        slot.Children.Add(status);
        organizerInlineSlot=slot;organizerInlineStatus=status;
        items.Children.Add(slot);
        organizerInlineTimer.Start();
        slot.Loaded+=(_,_)=>{if(ReferenceEquals(organizerInlineSlot,slot))LayoutOrganizerInline();};
    }
    void HideOrganizerInline()
    {
        if(organizerInlineShown&&organizerInlineHost!=0&&InlineIsWindow(organizerInlineHost))
            InlineShow(organizerInlineHost,0);
        organizerInlineShown=false;
    }
    void ClearOrganizerInlineSlot()
    {
        HideOrganizerInline();organizerInlineSlot=null;organizerInlineStatus=null;
        organizerInlineTimer.Stop();
    }
    void ResetOrganizerInlineRetry()
    {
        organizerInlineRequested=false;organizerInlineRequestAt=default;
    }
    bool InlineEligible=>!closed&&!minimized&&!modal&&!organizerInlineClosing&&vm.Page=="groups"&&
        vm.Organizer.B("ready")&&organizerInlineSlot!=null;

    bool InlineHostVisible()=>InlineEligible&&organizerInlineHost!=0&&organizerInlineShown&&InlineVisible(organizerInlineHost);
    uint InlineEnginePid()=>uint.TryParse(vm.Organizer.S("pid"),out uint pid)?pid:0;
    nint FindInlineChild(string cls,uint pid,bool visibleOnly=false)
    {
        if(pid==0||organizerInlineHost==0||!InlineIsWindow(organizerInlineHost))return 0;
        nint child=InlineFind(organizerInlineHost,0,cls,null);
        return child!=0&&InlinePid(child,out uint actual)!=0&&actual==pid&&
            (!visibleOnly||InlineVisible(child))?child:0;
    }
    // Tests verify the same child HWND and native WebView from the user route.
    nint OrganizerNativeSettingsWindow(uint pid,bool visibleOnly=true)=>FindInlineChild(InlineSettingsClass,pid,visibleOnly);
    async Task<uint> OrganizerProcessId()
    {
        var status=(await OrganizerCli("status")) as Obj;
        uint owned=InlineEnginePid();
        if(status==null||owned==0||!uint.TryParse(status.S("pid"),out uint actual)||actual!=owned)
            throw new IOException(L("Could not verify the running organizer.","تعذر التحقق من محرك التنظيم العامل."));
        return owned;
    }

    void LayoutOrganizerInline()
    {
        if(!InlineEligible){HideOrganizerInline();return;}
        var slot=organizerInlineSlot!;
        if(slot.XamlRoot==null||!slot.IsLoaded||slot.ActualWidth<20||slot.ActualHeight<20||
            Content is not UIElement visual||!InlineClient(hwnd,out var cr)) {HideOrganizerInline();return;}
        try
        {
            var q=slot.TransformToVisual(visual).TransformBounds(new Windows.Foundation.Rect(0,0,slot.ActualWidth,slot.ActualHeight));
            var v=scroll.TransformToVisual(visual).TransformBounds(new Windows.Foundation.Rect(0,0,scroll.ActualWidth,scroll.ActualHeight));
            double dpi=slot.XamlRoot.RasterizationScale;
            int l=(int)Math.Round(q.X*dpi),t=(int)Math.Round(q.Y*dpi),
                r=(int)Math.Round((q.X+q.Width)*dpi),b=(int)Math.Round((q.Y+q.Height)*dpi);
            // Clip to the actual scroll viewport and client area; the native
            // child keeps its full logical bounds, potentially offset inside
            // the clipped host. No child may cover toolbar/sidebar/popups.
            int x=Math.Max(cr.Left,Math.Max(l,(int)Math.Ceiling(v.X*dpi))),
                y=Math.Max(cr.Top,Math.Max(t,(int)Math.Ceiling(v.Y*dpi))),
                right=Math.Min(cr.Right,Math.Min(r,(int)Math.Floor((v.X+v.Width)*dpi))),
                bottom=Math.Min(cr.Bottom,Math.Min(b,(int)Math.Floor((v.Y+v.Height)*dpi)));
            if(right-x<55||bottom-y<40){HideOrganizerInline();return;}
            if(organizerInlineHost==0||!InlineIsWindow(organizerInlineHost))
            {
                organizerInlineHost=InlineCreate(0,"Static",InlineHostName,ChildStyle|ClipChildren|ClipSiblings,0,0,1,1,hwnd,0,0,0);
                if(organizerInlineHost==0)throw new IOException(L("Could not create the organizer panel.","تعذر إنشاء لوحة التنظيم."));
                organizerInlineHostBounds=default;organizerInlineChildBounds.Clear();ResetOrganizerInlineRetry();
            }
            var bounds=(x,y,right-x,bottom-y);
            if(!organizerInlineShown||organizerInlineHostBounds!=bounds)
            {
                if(!InlinePosition(organizerInlineHost,0,bounds.x,bounds.y,bounds.Item3,bounds.Item4,NoActivate|ShowPos))
                    throw new IOException(L("Could not position the organizer panel.","تعذر تحديد موضع لوحة التنظيم."));
                organizerInlineHostBounds=bounds;organizerInlineShown=true;
            }
            uint pid=InlineEnginePid();
            if(pid==0)return;
            if(organizerInlineEngine!=pid){organizerInlineEngine=pid;ResetOrganizerInlineRetry();organizerInlineChildBounds.Clear();}
            nint settings=FindInlineChild(InlineSettingsClass,pid),smart=FindInlineChild(InlineSmartClass,pid);
            foreach(var child in new[]{settings,smart})
            {
                if(child==0)continue;
                var cb=(l-x,t-y,Math.Max(1,r-l),Math.Max(1,b-t));
                if(!organizerInlineChildBounds.TryGetValue(child,out var old)||old!=cb)
                {
                    if(InlinePosition(child,0,cb.Item1,cb.Item2,cb.Item3,cb.Item4,NoActivate|NoZOrder|AsyncPos))
                        organizerInlineChildBounds[child]=cb;
                }
            }
            if(!organizerInlineRequested&&!organizerInlineRequesting&&InlineHostVisible()) _=AttachOrganizerInlineAsync();
            else if(settings==0&&organizerInlineRequestAt!=default&&DateTime.UtcNow-organizerInlineRequestAt>TimeSpan.FromSeconds(18))
            {
                if(organizerInlineStatus!=null)organizerInlineStatus.Text=L("Integrated settings have not loaded. Select Refresh status to retry; check the WebView2 Runtime if needed.",
                    "لم تكتمل إعدادات التنظيم المدمجة. اختر «تحديث الحالة» للمحاولة؛ تحقق من WebView2 Runtime عند الحاجة.");
                HideOrganizerInline();
                // The native host is blank; don't keep it over our error text.
                organizerInlineTimer.Stop();
            }
        }
        catch(Exception ex)
        {
            Program.Log("Organizer inline layout "+ex.GetType().Name+": "+ex.Message);
            if(organizerInlineStatus!=null)organizerInlineStatus.Text=L("Integrated settings unavailable. Refresh status to retry.","تعذرت الإعدادات المدمجة. حدّث الحالة للمحاولة.");
            HideOrganizerInline();organizerInlineTimer.Stop();
        }
    }
    async Task AttachOrganizerInlineAsync()
    {
        organizerInlineRequesting=true;organizerInlineRequested=true;organizerInlineRequestAt=DateTime.UtcNow;
        try { await OrganizerCli("settings","open-ui"); }
        catch(Exception ex)
        {
            Program.Log("Organizer inline attach "+ex.GetType().Name+": "+ex.Message);
            if(organizerInlineStatus!=null)organizerInlineStatus.Text=L("Could not attach the organizer settings. Refresh status to retry.","تعذر تحميل إعدادات التنظيم. حدّث الحالة للمحاولة.");
            HideOrganizerInline();organizerInlineTimer.Stop();
        }
        finally { organizerInlineRequesting=false; }
    }
    async Task<bool> PrepareOrganizerInlineClose()
    {
        if(organizerInlineHost==0)return true;
        organizerInlineClosing=true;HideOrganizerInline();
        uint pid=InlineEnginePid();
        foreach(var cls in new[]{InlineSmartClass,InlineSettingsClass})
            if(FindInlineChild(cls,pid) is var child&&child!=0) InlinePost(child,0x0010,0,0);
        for(int i=0;i<28;i++){
            if(FindInlineChild(InlineSettingsClass,pid)==0&&FindInlineChild(InlineSmartClass,pid)==0){ReleaseOrganizerInline();return true;}
            await Task.Delay(100);
        }
        organizerInlineClosing=false;
        if(vm.Page=="groups"&&organizerInlineSlot!=null)organizerInlineTimer.Start();
        Warn(L("Finish or cancel the organizer's current edit before closing Ouzen.","أكمل أو ألغِ تحرير منظّم سطح المكتب الحالي قبل إغلاق أوزن."));
        return false;
    }
    void ReleaseOrganizerInline()
    {
        organizerInlineTimer.Stop();HideOrganizerInline();
        if(organizerInlineHost!=0&&InlineIsWindow(organizerInlineHost)) InlineDestroy(organizerInlineHost);
        organizerInlineHost=0;organizerInlineShown=false;organizerInlineChildBounds.Clear();
    }
}
