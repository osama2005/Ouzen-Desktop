using Microsoft.UI.Xaml.Automation;
using Microsoft.Win32;
using Windows.UI.ViewManagement;

namespace Ouzen;

internal sealed partial class MainWindow
{
    readonly record struct WindowsAccentSnapshot(WindowsAccentMode Mode,bool? HighContrast,string? Hex);
    string? priorWallpaperAccent;
    string? accentScopePath,accentScopeTarget,accentResult;
    bool accentApplyIntent;
    enum WindowsAccentLaunch { Accepted,Failed,Unconfirmed }

    bool AccentScope(string path,string target)=>string.Equals(accentScopePath,path,StringComparison.OrdinalIgnoreCase)&&accentScopeTarget==target;
    void ResetWindowsAccentIntent()
    {
        accentApplyIntent=false;
        accentScopePath=accentScopeTarget=accentResult=null;
    }
    void BindWindowsAccentScope(string path,string target)
    {
        if(AccentScope(path,target))return;
        ResetWindowsAccentIntent();
        accentScopePath=path;accentScopeTarget=target;
    }
    bool ConsumeWindowsAccentIntent(string path,string target,ToggleSwitch? visible)
    {
        bool requested=AccentScope(path,target)&&visible?.IsEnabled==true&&(accentApplyIntent||visible.IsOn);
        accentApplyIntent=false;accentResult=null;
        Program.Log($"Wallpaper accent apply intent={(requested?"opt-in":"off")}");
        return requested;
    }
    void WindowsAccentResult(string source,string target,string outcome,string message,bool success=false)
    {
        Program.Log($"Wallpaper accent outcome={outcome}");
        if(closed||!AccentScope(source,target))return;
        accentResult=message;
        Draw();
        Warn(message,success);
    }

    // Supported Windows read-only interfaces:
    // UISettings.GetColorValue(UIColorType.Accent) reads the real OS accent.
    // Microsoft's Windows Backup / Restore settings-status reference documents
    // HKCU\Control Panel\Desktop\AutoColorization (DWORD 0/1). Read it only;
    // there is no supported programmatic setter in that contract.
    // https://learn.microsoft.com/windows/apps/develop/settings/settings-common#personalization---colors
    // https://learn.microsoft.com/windows/apps/develop/launch/launch-settings
    WindowsAccentSnapshot ReadWindowsAccent()
    {
        var mode=WindowsAccentMode.Unknown;
        bool? highContrast=null;
        string? hex=null;
        try
        {
            using var desktop=Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop",writable:false);
            if(desktop?.GetValue("AutoColorization",null,RegistryValueOptions.DoNotExpandEnvironmentNames) is int value&&
                desktop.GetValueKind("AutoColorization")==RegistryValueKind.DWord)
                mode=value switch{0=>WindowsAccentMode.Manual,1=>WindowsAccentMode.Automatic,_=>WindowsAccentMode.Unknown};
        }
        catch(Exception error){Program.Log("Windows accent mode read: "+error.GetType().Name);}
        try{highContrast=new AccessibilitySettings().HighContrast;}
        catch(Exception error){Program.Log("Windows contrast read: "+error.GetType().Name);}
        try
        {
            var color=new UISettings().GetColorValue(UIColorType.Accent);
            hex=$"#{color.R:X2}{color.G:X2}{color.B:X2}";
        }
        catch(Exception error){Program.Log("Windows accent color read: "+error.GetType().Name);}
        return new(mode,highContrast,hex);
    }
    WallpaperDisplayAccent[] AccentDisplays()=>vm.Displays.OfType<Obj>()
        .Select(d=>new WallpaperDisplayAccent(d.S("id"),d.B("primary"),d.S("current"))).ToArray();

    string WindowsAccentInstruction()=>OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)
        ? L("In Windows Colors, set Accent color to Automatic.",
            "في إعدادات ألوان ويندوز، اختر «تلقائي» من لون التمييز.")
        : L("In Windows Colors, enable Automatically pick an accent color from my background.",
            "في إعدادات ألوان ويندوز، فعّل «اختيار لون تمييز تلقائيًا من خلفيتي».");

    string WindowsAccentRestoreHint()=>L("To stop matching, choose Manual in Windows Colors and select your previous color. Ouzen does not alter the Windows theme or undo color choices you make there.",
        "لإيقاف المطابقة، اختر اللون اليدوي من ألوان ويندوز وحدّد لونك السابق. لا يغيّر أوزن ثيم ويندوز أو يتراجع عن اختياراتك هناك.");

    async Task<WindowsAccentLaunch> LaunchWindowsAccentPage()
    {
        try
        {
            bool accepted=await Windows.System.Launcher.LaunchUriAsync(new Uri(WindowsWallpaperAccentLogic.ColorsPage));
            return accepted?WindowsAccentLaunch.Accepted:WindowsAccentLaunch.Failed;
        }
        catch(Exception error)
        {
            Program.Log($"Windows Colors launch {error.GetType().Name} 0x{error.HResult:X8}: {error.Message}");
            return WindowsAccentLaunch.Failed;
        }
    }
    async Task<WindowsAccentLaunch> OpenWindowsAccentPage()
    {
        try{return await LaunchWindowsAccentPage().WaitAsync(TimeSpan.FromSeconds(8));}
        catch(TimeoutException)
        {
            // The OS may still complete an outstanding request; do not wrongly
            // report that the page opened, nor that it definitely did not.
            Program.Log("Windows Colors launch unconfirmed after timeout");
            return WindowsAccentLaunch.Unconfirmed;
        }
    }

    ToggleSwitch? AddWindowsAccentChoice(StackPanel panel,Wall wallpaper,string target)
    {
        BindWindowsAccentScope(wallpaper.Path,target);
        if(wallpaper.Type!="image")
        {
            panel.Children.Add(Hint(L("Windows automatic accent follows its still background, not a live video or GIF.",
                "لون ويندوز التلقائي يتبع خلفيته الثابتة، وليس فيديو أو GIF متحركًا.")));
            return null;
        }
        var current=ReadWindowsAccent();
        var card=Stack(6);
        card.Children.Add(Txt(L("Windows accent color","لون تمييز ويندوز"),15,true,fg,true));
        string mode=current.HighContrast==true?L("High contrast is active","ثيم التباين العالي مفعّل"):
            current.Mode switch
            {
                WindowsAccentMode.Automatic=>L("Automatic is already on","التلقائي مفعّل بالفعل"),
                WindowsAccentMode.Manual=>L("Manual color","لون يدوي"),
                _=>L("Automatic mode status unavailable","تعذّرت قراءة وضع اللون")
            };
        var status=Hint(mode);
        AutomationProperties.SetAutomationId(status,"Ouzen.Wallpaper.WindowsAccent.Mode");
        AutomationProperties.SetName(status,mode);
        card.Children.Add(status);
        string visibleAccent=current.Hex??L("Unavailable","غير متاح");
        var row=Row(6);
        if(current.Hex!=null)
            row.Children.Add(new Border{Width=19,Height=19,CornerRadius=new(9),Background=Brush(current.Hex),
                BorderThickness=new(1),BorderBrush=Brush(border)});
        var readback=Txt(visibleAccent,12,true,fg);
        readback.FlowDirection=FlowDirection.LeftToRight;
        AutomationProperties.SetAutomationId(readback,"Ouzen.Wallpaper.WindowsAccent.Current");
        AutomationProperties.SetName(readback,visibleAccent);
        row.Children.Add(readback);
        card.Children.Add(Pair(Hint(L("Current Windows color","لون ويندوز الحالي")),row,4));
        // One apply only. Preserve consent through harmless layout/poll
        // redraws of THIS same image and display; another selection or page,
        // ineligible contrast/safe mode, or Apply clears this transient intent.
        bool targetAllowed=WindowsWallpaperAccentLogic.IsTargetAllowed(target,AccentDisplays());
        bool enabled=targetAllowed&&current.HighContrast==false&&!vm.Safe;
        if(!enabled)accentApplyIntent=false;
        var opt=Toggle(card,L("Match Windows accent on this apply","مطابقة لون ويندوز عند تعيين الخلفية"),accentApplyIntent,
            value=>{if(AccentScope(wallpaper.Path,target))accentApplyIntent=enabled&&value;});
        AutomationProperties.SetAutomationId(opt,"Ouzen.Wallpaper.WindowsAccent.OptIn");
        opt.IsEnabled=enabled;
        card.Children.Add(Hint(current.HighContrast!=false
            ?L("Matching is unavailable while high contrast is active or its status cannot be verified.",
                "المطابقة غير متاحة عند تفعيل التباين العالي أو تعذّر التحقّق منه.")
            :vm.Safe
                ?L("Leave safe mode before using this option.","غادر الوضع الآمن قبل استخدام هذا الخيار.")
                :!targetAllowed
                    ?L("Windows uses one accent. Choose the primary display or all displays.","لويندوز لون تمييز واحد. اختر الشاشة الأساسية أو جميع الشاشات.")
                    :current.Mode==WindowsAccentMode.Automatic
                        ?L("Windows chooses the accent itself whenever its background changes, even with this switch off.",
                            "يختار ويندوز اللون بنفسه عند تغيير خلفيته، حتى مع إيقاف هذا الخيار.")
                        :L("After a confirmed wallpaper apply, open Windows Colors so you can enable its Automatic option. No color changes until you choose it there.",
                            "بعد تأكيد تطبيق الخلفية تُفتح ألوان ويندوز لتفعيل الخيار التلقائي بنفسك. لا تُغيّر الألوان إلى أن تختاره هناك.")));
        if(accentResult!=null)
        {
            // A completion message belongs in the actual inspector, not only
            // in a transient global banner which a layout redraw can dismiss.
            var completion=Hint(accentResult);
            AutomationProperties.SetAutomationId(completion,"Ouzen.Wallpaper.WindowsAccent.Result");
            AutomationProperties.SetName(completion,accentResult);
            card.Children.Add(completion);
        }
        if(priorWallpaperAccent!=null)
        {
            var prior=Txt(L("Previous Windows color: ","لون ويندوز السابق: ")+priorWallpaperAccent,12,false,muted,true);
            AutomationProperties.SetAutomationId(prior,"Ouzen.Wallpaper.WindowsAccent.Previous");
            card.Children.Add(prior);
        }
        var open=Btn(L("Open Windows Colors","فتح ألوان ويندوز"),async()=>
        {
            var launched=await OpenWindowsAccentPage();
            if(launched!=WindowsAccentLaunch.Accepted)
                Warn(launched==WindowsAccentLaunch.Unconfirmed
                    ?L("Windows did not confirm opening its Colors page. Use Settings > Personalization > Colors.",
                        "لم يؤكّد ويندوز فتح صفحة الألوان. افتح الإعدادات > تخصيص > الألوان.")
                    :L("Windows Colors did not open. Use Settings > Personalization > Colors.",
                        "لم تُفتح ألوان ويندوز. افتح الإعدادات > تخصيص > الألوان."));
        },false,"\uE8A7");
        AutomationProperties.SetAutomationId(open,"Ouzen.Wallpaper.WindowsAccent.OpenColors");
        open.HorizontalAlignment=HorizontalAlignment.Stretch;
        card.Children.Add(open);
        var refresh=Act(L("Refresh Windows color status","تحديث حالة لون ويندوز"),()=>{Draw();});
        AutomationProperties.SetAutomationId(refresh,"Ouzen.Wallpaper.WindowsAccent.Refresh");
        refresh.HorizontalAlignment=HorizontalAlignment.Stretch;
        card.Children.Add(refresh);
        card.Children.Add(Hint(WindowsAccentRestoreHint()));
        panel.Children.Add(Box(card,10));
        return opt;
    }

    async Task CompleteWindowsAccentApply(WindowsAccentSnapshot before,string source,string path,string target)
    {
        // The Windows native readback can arrive shortly after SetWallpaper.
        // Re-read boundedly, but never bypass a safe-mode or engine warning.
        bool confirmed=WindowsWallpaperAccentLogic.Confirmed(path,target,AccentDisplays(),vm.Safe,vm.Warning);
        for(int attempt=0;!confirmed&&attempt<6&&!vm.Safe&&vm.Warning.Length==0&&!closed;attempt++)
        {
            await Task.Delay(250);
            if(closed)return;
            try{await vm.Read();}
            catch(Exception error)
            {
                Program.Log($"Wallpaper accent native read {error.GetType().Name} 0x{error.HResult:X8}");
                break;
            }
            confirmed=WindowsWallpaperAccentLogic.Confirmed(path,target,AccentDisplays(),vm.Safe,vm.Warning);
        }
        if(closed)return;
        if(!confirmed)
        {
            WindowsAccentResult(source,target,"not-confirmed",L("Windows did not confirm this static wallpaper on the requested displays. No Windows color action was taken.",
                "لم يؤكّد ويندوز الخلفية الثابتة على الشاشات المطلوبة. لم يُتّخذ أي إجراء للألوان.")+
                (vm.Warning.Length>0?" "+vm.Warning:""));
            return;
        }
        if(before.HighContrast!=false)
        {
            WindowsAccentResult(source,target,"contrast-unavailable",L("High contrast is active or unavailable to read. No Windows color action was taken.",
                "التباين العالي مفعّل أو تعذّرت قراءته. لم يُتّخذ أي إجراء للألوان."));
            return;
        }
        if(!AccentScope(source,target)){Program.Log("Wallpaper accent outcome=selection-changed");return;}
        priorWallpaperAccent=before.Hex;
        // The native wallpaper is already confirmed. Let the OS carry out its
        // own existing automatic accent policy; its recomputation may be later.
        await Task.Delay(500);
        if(closed||!AccentScope(source,target))return;
        var after=ReadWindowsAccent();
        var action=WindowsWallpaperAccentLogic.Decide(true,true,after.HighContrast,after.Mode);
        if(action==WindowsAccentAction.Unavailable)
        {
            WindowsAccentResult(source,target,"contrast-unavailable",L("High contrast became active or could not be verified. No Windows color action was taken.",
                "أصبح التباين العالي مفعّلًا أو تعذّر التحقّق منه. لم يُتّخذ أي إجراء للألوان."));
            return;
        }
        if(action==WindowsAccentAction.ObserveWindows)
        {
            WindowsAccentResult(source,target,"native-automatic",L("Wallpaper confirmed. Windows Automatic is on; Windows chooses its own accent. Current Windows color: ",
                "تأكّد تعيين الخلفية. الوضع التلقائي في ويندوز مفعّل وهو يختار اللون. اللون الحالي: ")+
                (after.Hex??L("Unavailable","غير متاح")),true);
            return;
        }
        if(action==WindowsAccentAction.OpenWindowsSettings)
        {
            var opened=await OpenWindowsAccentPage();
            if(closed)return;
            string outcome=opened==WindowsAccentLaunch.Accepted?"settings-requested":opened==WindowsAccentLaunch.Unconfirmed?"settings-unconfirmed":"settings-failed";
            string message=opened switch
            {
                WindowsAccentLaunch.Accepted=>L("Wallpaper confirmed. Requested Windows Colors. ","تأكّد تعيين الخلفية. طُلب فتح ألوان ويندوز. "),
                WindowsAccentLaunch.Unconfirmed=>L("Wallpaper confirmed, but Windows did not confirm the Colors request. Open Settings > Personalization > Colors. ",
                    "تأكّد تعيين الخلفية لكن لم يؤكّد ويندوز طلب الألوان. افتح الإعدادات > تخصيص > الألوان. "),
                _=>L("Wallpaper confirmed, but Windows Colors did not open. Open Settings > Personalization > Colors. ",
                    "تأكّد تعيين الخلفية لكن لم تُفتح ألوان ويندوز. افتح الإعدادات > تخصيص > الألوان. ")
            };
            WindowsAccentResult(source,target,outcome,message+WindowsAccentInstruction());
        }
    }
}
