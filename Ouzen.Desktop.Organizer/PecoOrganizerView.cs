using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Automation;

namespace Ouzen;

internal sealed partial class MainWindow
{
    Arr organizerFences = new();
    string organizerActivationSnapshot="", organizerActivationMessage="";
    bool organizerActivationSuccess;
    async Task ArrangeOnExplicitActivation()
    {
        organizerActivationSnapshot="";
        organizerActivationSuccess=false;
        try{
            var result=await OrganizerCli("rule","activate") as Obj;
            if(result==null)throw new IOException("Invalid organizer activation reply");
            int moved=result.I("moved",-1);
            string snapshot=result.S("snapshotId");
            if(moved<0)throw new IOException("Invalid organizer activation count");
            if(moved>0&&Guid.TryParse(snapshot,out _))organizerActivationSnapshot=snapshot;
            if(result.S("warning").Length>0 || (moved>0&&organizerActivationSnapshot.Length==0)){
                organizerActivationMessage=L("Organization may have changed but its save could not be confirmed. Check Layout and backup; do not repeat automatically.",
                    "قد يكون ترتيب الأيقونات تغيّر، لكن تعذّر تأكيد الحفظ. راجع التخطيط والنسخ الاحتياطية؛ لن نعيد العملية تلقائيًا.");
                return;
            }
            organizerActivationSuccess=true;
            organizerActivationMessage=moved>0
                ?L($"Automatically arranged {moved} icons. Previous layout saved.",$"رُتّبت {moved} أيقونة تلقائيًا. حُفظ التخطيط السابق.")
                :L("No eligible inbox icons to arrange; existing groups were kept.","لا توجد أيقونات مؤهلة للترتيب؛ بقيت اللوحات الحالية كما هي.");
        }catch(Exception ex){
            Program.Log("Organizer activation arrangement "+ex.GetType().Name+": "+ex.Message);
            organizerActivationMessage=L("Automatic arrangement could not be confirmed. Review the organizer and its snapshots before retrying manually.",
                "تعذّر تأكيد الترتيب التلقائي. راجع المنظّم ونسخه الاحتياطية قبل إعادة المحاولة يدويًا.");
        }
    }
    async Task RestoreActivationLayout()
    {
        string snapshot=organizerActivationSnapshot;
        if(!Guid.TryParse(snapshot,out _))return;
        if(!await Confirm(L("Restore the full organizer layout saved before activation? Later layout edits may be replaced; files themselves are not moved.",
            "استعادة تخطيط المنظّم الكامل المحفوظ قبل التفعيل؟ قد تُستبدل تعديلات التخطيط اللاحقة، ولن تُنقل الملفات نفسها.")))return;
        var result=await OrganizerCli("snapshot","restore",snapshot) as Obj;
        if(result==null||!result.B("changed")||!string.Equals(result.S("restored"),snapshot,StringComparison.OrdinalIgnoreCase)||result.S("warning").Length>0)
            throw new IOException(L("Restore could not be confirmed. Check Layout and backup.","تعذّر تأكيد الاستعادة. راجع التخطيط والنسخ الاحتياطية."));
        organizerActivationSnapshot="";
        organizerActivationSuccess=true;
        organizerActivationMessage=L("Layout before automatic organization restored.","أُعيد التخطيط السابق للترتيب التلقائي.");
        Draw();
    }
    // All requests go to the bundled CLI's Ouzen-only named pipe. No shell parsing
    // or public network lookup is involved; the core confirms an owned, ready engine.
    async Task<Node?> OrganizerCli(params string[] args)
    {
        await vm.Read();
        if(args.Length==2&&args[0]=="settings"&&args[1]=="open-ui"&&!InlineHostVisible())
            throw new InvalidOperationException(L("Return to Desktop Organization to load the integrated settings.","ارجع إلى بيكو فنس لتحميل الإعدادات المدمجة."));
        if(!vm.Organizer.B("ready"))
            throw new InvalidOperationException(L("Enable PecoFence first.","فعّل بيكو فنس أولًا."));
        var exe=Path.Combine(AppContext.BaseDirectory,"OrganizerEngine","pecofence-cli.exe");
        var info=new ProcessStartInfo(exe){
            UseShellExecute=false, CreateNoWindow=true,
            RedirectStandardOutput=true, RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,
            WorkingDirectory=Path.GetDirectoryName(exe)!
        };
        info.Environment.Remove("PECOFENCE_INSTANCE");
        info.Environment.Remove("OPENFENCE_INSTANCE");
        foreach(string a in new[]{"--compact","--timeout","12000"}.Concat(args))info.ArgumentList.Add(a);
        using var p=Process.Start(info)??throw new IOException(L("Organizer command failed to start.","تعذر تشغيل أمر التنظيم."));
        var stdout=p.StandardOutput.ReadToEndAsync();
        var stderr=p.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(16));
        try{await p.WaitForExitAsync(timeout.Token);}
        catch(OperationCanceledException){
            throw new IOException(L("Organizer did not reply. Refresh before repeating the action.","لم يرد محرك التنظيم. حدّث الحالة قبل تكرار الإجراء."));
        }
        var result=await stdout;
        var error=await stderr;
        if(p.ExitCode!=0)
            throw new IOException(L("Organizer command failed: ","تعذر تنفيذ أمر التنظيم: ")+error.Trim());
        return string.IsNullOrWhiteSpace(result)?null:Node.Parse(result);
    }
    static Arr OrganizerArray(Node? result)
        =>result as Arr??result?["result"] as Arr??new Arr();
    async Task LoadOrganizerPanels(bool draw=true)
    {
        organizerFences=OrganizerArray(await OrganizerCli("fence","list"));
        if(draw) Draw();
    }
    async Task OrganizerLifecycle(bool start)
    {
        if(start&&!await Confirm(L(
            "Enable PecoFence and automatically arrange eligible unassigned icons once? Locked or manually placed items stay where they are. A previous layout is saved before sorting. Files themselves are not moved.",
            "تفعيل بيكو فنس وترتيب الأيقونات المؤهلة غير المصنفة تلقائيًا مرة واحدة؟ تبقى العناصر المقفلة أو المرتبة يدويًا في مكانها. يُحفظ التخطيط السابق قبل الفرز، ولا تُنقل الملفات نفسها.")))return;
        if(!start) HideOrganizerInline();
        else { organizerActivationSnapshot="";organizerActivationMessage="";organizerActivationSuccess=false; }
        await vm.Change(start?"organizerStart":"organizerStop");
        Draw();
        for(int i=0;i<40;i++){
            await Task.Delay(300);
            await vm.Read();
            if(start&&vm.Organizer.B("ready")){
                await ArrangeOnExplicitActivation();
                Draw();
                return;
            }
            if(!start&&!vm.Organizer.B("active")){
                organizerFences=new Arr();organizerActivationMessage="";organizerActivationSnapshot="";Draw();return;
            }
            if(start&&!vm.Organizer.B("active"))
                throw new IOException(L("PecoFence closed before it became ready. Close any other standalone organizer and try again.",
                    "أُغلق محرك بيكو فنس قبل أن يجهز. أغلق أي منظّم مستقل آخر وحاول ثانية."));
        }
        Draw();
        Warn(L("PecoFence transition is still pending. Refresh status in a moment.","تغيير حالة بيكو فنس لم يكتمل بعد. حدّث الحالة بعد قليل."));
    }
    async Task OrganizerAction(params string[] args)
    {
        await OrganizerCli(args);
        await LoadOrganizerPanels();
    }

    FrameworkElement BuildPecoBlurredSettingsPreview(bool active, bool canEnable, string statusNote)
    {
        // Underlay: faithful visual preview of the original embedded PecoFence settings page.
        var underlay = new Grid
        {
            FlowDirection = Reading,
            Background = Brush(Palette.Background),
            IsHitTestVisible = false,
            Opacity = light ? 0.50 : 0.46,
            ColumnSpacing = 12,
            Padding = new Thickness(14)
        };
        underlay.ColumnDefinitions.Add(new() { Width = new GridLength(220) });
        underlay.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });

        // Sidebar matching the real PecoFence navigation
        var sidePanel = Stack(8);
        var brandRow = Row(8);
        brandRow.Children.Add(new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            Background = Brush(Tint(elevated, WorkspaceAccent, 0.22)),
            Child = Symbol("\uE81E", 15, WorkspaceAccent)
        });
        brandRow.Children.Add(Txt("Ouzen Desktop", 14, true, fg));
        sidePanel.Children.Add(brandRow);

        var fakeSearch = new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = Brush(elevated),
            BorderBrush = Brush(border),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 7, 10, 7),
            Child = Pair(Txt(L("Search settings", "ابحث في الإعدادات"), 12, false, muted), Symbol("\uE721", 13, muted), 6)
        };
        sidePanel.Children.Add(fakeSearch);

        var navItems = new[]
        {
            (L("General", "عام"), "\uE713", true),
            (L("Preview & Search", "المعاينة والبحث"), "\uE721", false),
            (L("Fences", "اللوحات"), "\uE81E", false),
            (L("Appearance", "المظهر"), "\uE790", false),
            (L("Sorting Rules", "قواعد الفرز"), "\uE8CB", false),
            (L("Tools", "الأدوات"), "\uE90F", false)
        };
        foreach (var (label, glyph, selected) in navItems)
        {
            var row = Row(9);
            row.Children.Add(Symbol(glyph, 15, selected ? WorkspaceAccent : muted));
            row.Children.Add(Txt(label, 13, selected, selected ? fg : muted));
            sidePanel.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 9, 12, 9),
                Background = Brush(selected ? Tint(surface, WorkspaceAccent, 0.14) : surface, selected ? (byte)255 : (byte)110),
                BorderBrush = Brush(selected ? WorkspaceAccent : border, selected ? (byte)220 : (byte)80),
                BorderThickness = new Thickness(1),
                Child = row
            });
        }
        var sideBox = new Border
        {
            CornerRadius = new CornerRadius(14),
            Background = Brush(surface),
            BorderBrush = Brush(border),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12),
            Child = sidePanel
        };
        underlay.Children.Add(sideBox);

        // Main settings content mock matching real PecoFence settings rows
        var content = Stack(10);
        content.Children.Add(Txt(L("General", "عام"), 19, true, fg));

        Border MockSettingRow(string title, string glyph, FrameworkElement trailing)
        {
            var left = Row(10);
            left.Children.Add(Symbol(glyph, 16, muted));
            left.Children.Add(Txt(title, 13, true, fg));
            return new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = Brush(surface),
                BorderBrush = Brush(border),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 11, 14, 11),
                Child = Pair(left, trailing, 12)
            };
        }

        var colorDots = Row(6);
        foreach (var hex in new[] { "#7A7E85", "#9B6EF3", "#E95D6A", "#F47E20", "#22B573", "#38BDF8" })
            colorDots.Children.Add(new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Brush(hex) });
        content.Children.Add(MockSettingRow(L("Icon tinting", "تلوين الأيقونات"), "\uE790", colorDots));

        content.Children.Add(MockSettingRow(
            L("Tint intensity", "شدة تلوين الأيقونات"), "\uE9E9",
            new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = Brush(elevated),
                BorderBrush = Brush(border),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 5, 12, 5),
                Child = Txt(L("Medium", "متوسطة"), 12, false, muted)
            }));

        content.Children.Add(MockSettingRow(
            L("Blend icons with wallpaper", "دمج الأيقونات مع الخلفية"), "\uE706",
            new Border { Width = 38, Height = 20, CornerRadius = new CornerRadius(10), Background = Brush(elevated), BorderBrush = Brush(border), BorderThickness = new Thickness(1) }));

        content.Children.Add(MockSettingRow(
            L("Show shortcut arrows", "إظهار أسهم الاختصارات"), "\uE71B",
            new Border { Width = 38, Height = 20, CornerRadius = new CornerRadius(10), Background = Brush(WorkspaceAccent) }));

        content.Children.Add(Txt(L("Desktop & Startup", "سطح المكتب وبدء التشغيل"), 14, true, muted));
        content.Children.Add(MockSettingRow(
            L("Windows desktop icons", "أيقونات سطح مكتب Windows"), "\uECA5",
            new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = Brush(elevated),
                BorderBrush = Brush(border),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 5, 12, 5),
                Child = Txt(L("Hidden (recommended)", "مخفي (مستحسن)"), 12, false, muted)
            }));

        content.Children.Add(MockSettingRow(
            L("Auto-arrange desktop fences", "ترتيب تلقائي للوحات سطح المكتب"), "\uE81E",
            new Border { Width = 38, Height = 20, CornerRadius = new CornerRadius(10), Background = Brush(WorkspaceAccent) }));

        Grid.SetColumn(content, 1);
        underlay.Children.Add(content);

        // Real WinUI 3 frosted blur overlay obscuring the original settings until activated
        var blurOverlay = new Border
        {
            CornerRadius = new CornerRadius(20),
            BorderBrush = Brush(NeonEdge(border, 0.35), 185),
            BorderThickness = new Thickness(1),
            Background = new AcrylicBrush
            {
                TintColor = Colour(PaletteId == "glass" && !light ? "#0C1422" : Palette.Background),
                TintOpacity = light ? 0.48 : 0.62,
                TintLuminosityOpacity = light ? 0.72 : 0.68,
                FallbackColor = Colour(PaletteId == "glass" && !light ? "#0C1422" : Palette.Background, 212)
            }
        };

        // Crisp centered activation card sitting above the blur
        var card = Stack(12);
        card.MaxWidth = 440;
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Center;

        var badgeFill = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) };
        badgeFill.GradientStops.Add(new GradientStop { Offset = 0, Color = Colour(WorkspaceAccent, 52) });
        badgeFill.GradientStops.Add(new GradientStop { Offset = 1, Color = Colour("#8B7BFF", 44) });
        var iconBadge = new Border
        {
            Width = 60,
            Height = 60,
            CornerRadius = new CornerRadius(20),
            HorizontalAlignment = HorizontalAlignment.Center,
            Background = badgeFill,
            BorderBrush = Brush(WorkspaceAccent, 185),
            BorderThickness = new Thickness(1.2),
            Child = Symbol("\uE81E", 26, WorkspaceAccent)
        };
        card.Children.Add(iconBadge);

        var title = Txt(L("Original PecoFence Settings", "إعدادات بيكو فنس الأصلية"), 21, true, fg, true);
        title.TextAlignment = TextAlignment.Center;
        title.HorizontalAlignment = HorizontalAlignment.Center;
        card.Children.Add(title);

        var desc = Hint(L(
            "Enable PecoFence to reveal the original settings clearly and organize your desktop icons into virtual fences without moving your files.",
            "فعّل بيكو فنس لتظهر الإعدادات الأصلية بوضوح وتنظّم أيقونات سطح المكتب في لوحات افتراضية دون نقل ملفاتك."));
        desc.TextAlignment = TextAlignment.Center;
        card.Children.Add(desc);

        if (active)
        {
            var loading = Row(10);
            loading.HorizontalAlignment = HorizontalAlignment.Center;
            loading.Children.Add(new ProgressRing { IsActive = true, Width = 22, Height = 22, Foreground = Brush(WorkspaceAccent) });
            loading.Children.Add(Txt(L("Starting PecoFence settings…", "جارٍ تجهيز إعدادات بيكو فنس…"), 14, true, fg));
            card.Children.Add(loading);
        }
        else
        {
            var enable = Btn(L("Enable PecoFence", "تفعيل بيكو فنس"), () => OrganizerLifecycle(true), true, "\uE768");
            enable.HorizontalAlignment = HorizontalAlignment.Center;
            enable.MinHeight = 44;
            enable.CornerRadius = new CornerRadius(22);
            enable.Padding = new Thickness(28, 8, 28, 8);
            enable.IsEnabled = canEnable;
            AutomationProperties.SetAutomationId(enable, "Ouzen.Organizer.EnableOverlay");
            card.Children.Add(enable);

            if (!canEnable && statusNote.Length > 0)
            {
                var note = Hint(statusNote);
                note.TextAlignment = TextAlignment.Center;
                card.Children.Add(note);
            }
        }

        var promptBorder = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) };
        promptBorder.GradientStops.Add(new GradientStop { Offset = 0, Color = Colour(WorkspaceAccent, 170) });
        promptBorder.GradientStops.Add(new GradientStop { Offset = 1, Color = Colour("#8B7BFF", 145) });
        var promptBox = new Border
        {
            CornerRadius = new CornerRadius(24),
            Background = WorkspaceSurfaceBrush(),
            BorderBrush = WorkspaceGlow && !light ? promptBorder : Brush(NeonEdge(border, 0.55)),
            BorderThickness = new Thickness(1.2),
            Padding = new Thickness(32, 26, 32, 26),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = card
        };
        AutomationProperties.SetAutomationId(promptBox, "Ouzen.Organizer.BlurredPrompt");

        var container = new Grid { CornerRadius = new CornerRadius(20), FlowDirection = Reading };
        container.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = Brush(Palette.Background), Child = underlay });
        container.Children.Add(blurOverlay);
        container.Children.Add(promptBox);
        AutomationProperties.SetAutomationId(container, "Ouzen.Organizer.BlurredSettings");
        return container;
    }

    void PecoFencePage()
    {
        var engine = vm.Organizer;
        var active = engine.B("active");
        var ready = engine.B("ready");
        bool canEnable = engine.B("available") && !engine.B("conflict") && !vm.Safe;

        string stateLabel = !engine.B("available") ? L("Engine files unavailable", "ملفات المحرك غير متوفرة") :
            engine.B("stopping") ? L("Restoring desktop…", "جارٍ استعادة سطح المكتب…") :
            ready ? L("PecoFence active", "بيكو فنس يعمل") :
            active ? L("Starting PecoFence…", "جارٍ تشغيل بيكو فنس…") :
            engine.B("conflict") ? L("Another standalone organizer is open. Exit it first.", "منظّم مستقل آخر مفتوح. أغلقه أولًا.") :
            vm.Safe ? L("Leave Safe mode before enabling PecoFence.", "أوقف الوضع الآمن قبل تفعيل بيكو فنس.") :
            L("PecoFence off", "بيكو فنس متوقف");

        var controlBar = Stack(6);
        var headerRow = new Grid { FlowDirection = Reading, ColumnSpacing = 10 };
        headerRow.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        headerRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });

        var stateBadge = Row(8);
        stateBadge.Children.Add(new Border
        {
            Width = 10,
            Height = 10,
            CornerRadius = new CornerRadius(5),
            VerticalAlignment = VerticalAlignment.Center,
            Background = Brush(ready ? WorkspaceAccent : active ? "#F5A623" : muted)
        });
        var stateText = Txt(stateLabel, 15, true, fg, true);
        AutomationProperties.SetAutomationId(stateText, "Ouzen.Organizer.State");
        stateBadge.Children.Add(stateText);
        headerRow.Children.Add(stateBadge);

        var controls = Row(8);
        var toggleLabel = active ? L("Stop PecoFence", "إيقاف بيكو فنس") : L("Enable PecoFence", "تفعيل بيكو فنس");
        var toggle = Btn(toggleLabel, () => OrganizerLifecycle(!active), !active, active ? "\uE711" : "\uE768");
        AutomationProperties.SetAutomationId(toggle, "Ouzen.Organizer.Toggle");
        AutomationProperties.SetName(toggle, toggleLabel);
        toggle.IsEnabled = active || canEnable;
        controls.Children.Add(toggle);

        var refresh = Btn(L("Refresh status", "تحديث الحالة"), async () =>
        {
            await vm.Read();
            ResetOrganizerInlineRetry();
            Draw();
        }, false, "\uE72C");
        AutomationProperties.SetAutomationId(refresh, "Ouzen.Organizer.Refresh");
        AutomationProperties.SetName(refresh, L("Refresh status", "تحديث الحالة"));
        controls.Children.Add(refresh);

        var startSwitch = new ToggleSwitch
        {
            IsOn = S.B("organizerStartup"),
            OnContent = L("Start with Ouzen", "تشغيل مع أوزن"),
            OffContent = L("Start with Ouzen", "تشغيل مع أوزن"),
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(startSwitch, L("Start organizer when Ouzen starts", "تشغيل المنظّم عند بدء أوزن"));
        startSwitch.Toggled += (_, _) =>
        {
            if (rendering) return;
            bool v = startSwitch.IsOn;
            Run(async () => { var draft = S.Copy(); draft["organizerStartup"] = v; await Save(draft); });
        };
        controls.Children.Add(startSwitch);

        var controlsScroll = Strip(controls);
        Grid.SetColumn(controlsScroll, 1);
        headerRow.Children.Add(controlsScroll);
        controlBar.Children.Add(Box(headerRow, 10));

        if (ready && organizerActivationMessage.Length > 0)
        {
            var message = Txt(organizerActivationMessage, 13, true, organizerActivationSuccess ? WorkspaceAccent : fg, true);
            message.MaxLines = 2;
            message.TextTrimming = TextTrimming.CharacterEllipsis;
            AutomationProperties.SetAutomationId(message, "Ouzen.Organizer.ActivationResult");
            AutomationProperties.SetName(message, organizerActivationMessage);
            if (Guid.TryParse(organizerActivationSnapshot, out _))
            {
                var restore = Btn(L("Undo automatic arrangement", "تراجع عن الترتيب التلقائي"), RestoreActivationLayout, false, "\uE7A7");
                AutomationProperties.SetAutomationId(restore, "Ouzen.Organizer.ActivationUndo");
                AutomationProperties.SetName(restore, L("Undo automatic arrangement", "تراجع عن الترتيب التلقائي"));
                controlBar.Children.Add(Pair(message, restore, 8));
            }
            else controlBar.Children.Add(message);
        }

        if (ready)
        {
            // Mount the real native PecoFence WebView2 settings cleanly in full page.
            AddOrganizerInline(controlBar);
            return;
        }

        // Inactive or starting: display original PecoFence settings behind a frosted blur.
        var page = new Grid { FlowDirection = Reading, RowSpacing = 10 };
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        page.Children.Add(controlBar);

        var preview = BuildPecoBlurredSettingsPreview(active, canEnable, stateLabel);
        Grid.SetRow(preview, 1);
        page.Children.Add(preview);

        Grid.SetRow(page, 1);
        heading.Visibility = Visibility.Collapsed;
        scroll.Visibility = Visibility.Collapsed;
        body.Children.Add(page);
        organizerInlinePage = page;
    }
}
