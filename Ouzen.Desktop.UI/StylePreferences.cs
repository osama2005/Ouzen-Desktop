using Microsoft.Win32;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Automation;
namespace Ouzen;

internal sealed partial class MainWindow
{
    readonly record struct WorkspacePalette(string Background,string Rail,string Surface,string Elevated,string Border,string Text,string Muted,string Accent);
    // Old explicit/partial records still fall back to their saved palette.
    // Fresh and implicit-default profiles receive the Ouzen Glass palette.
    const string DefaultWorkspacePalette = "glass";
    string PaletteId => AppearanceStyle.S("workspacePalette",DefaultWorkspacePalette);
    WorkspacePalette Palette => S.B("accessContrast") ? (light
        ? new("#FFFFFF","#111111","#FFFFFF","#F0F0F0","#111111","#000000","#222222","#004B73")
        : new("#000000","#000000","#101010","#202020","#FFFFFF","#FFFFFF","#F0F0F0","#E8FF39")) : (PaletteId, light) switch
    {
        ("theme",_) => PaletteFromTheme(),
        ("glass",true) => new("#EEF3FA","#F5F8FD","#FFFFFF","#E6EEF9","#C5D4E8","#10192B","#4B5C78","#0078D4"),
        ("glass",false) => new("#0E1117","#121824","#161E2D","#1E283B","#2B3950","#F2F6FC","#9BA9BF","#5CC8FF"),
        (LimeTheme.Palette,true) => new("#E8E7DF","#25292A","#F7F6F0","#E9EAE0","#C4C8B9","#222722","#535C45","#556800"),
        (LimeTheme.Palette,false) => new(LimeTheme.Background,"#181B1D","#232628","#2D3033","#45494C",LimeTheme.Foreground,"#BCC1BE",LimeTheme.Accent),
        ("graphite",true) => new("#E7E4DD","#292A2D","#F5F3EF","#ECEAE5","#C8C4BB","#202322","#53564F","#526100"),
        ("graphite",false) => new("#1B1D1B","#30332F","#262A25","#343932","#4B5346","#F5F7EC","#BBC5AF","#E9FF53"),
        ("garnet",true) => new("#F8ECEE","#35151D","#FFF9FA","#F3DFE5","#DEC1CC","#35222C","#624552","#A33359"),
        ("garnet",false) => new("#32141D","#211116","#4A232D","#5C2E3C","#774655","#FFF1F5","#E0B7C3","#FFAD9D"),
        ("cocoa",true) => new("#F5EEE6","#271B14","#FFF9F1","#EFE0D0","#D8C2AA","#38271D","#614A39","#914B24"),
        ("cocoa",false) => new("#231711","#19100D","#37271E","#493326","#674D3D","#FFF3E7","#D7BDAB","#EDAB79"),
        ("lagoon",true) => new("#EAF4F3","#F6FCFB","#FCFFFE","#E4F0EF","#B8D3D0","#123031","#405E60","#06666A"),
        ("lagoon",false) => new("#0B181A","#102326","#182D31","#203A3D","#345358","#EDF9F8","#AAC7C8","#68DDD0"),
        ("clay",true) => new("#F7EEE7","#FFFAF6","#FFFDFB","#F3E6DD","#DAC5B6","#352820","#665146","#9A442A"),
        ("clay",false) => new("#1D1512","#2B201B","#352822","#423228","#5F4738","#FFF2E8","#D2B9A9","#FFAA81"),
        ("ink",true) => new("#EEF0F3","#F9FAFC","#FFFFFF","#E8EBF1","#CCD2DE","#192131","#4A556A","#355989"),
        ("ink",false) => new("#101318","#171C24","#1F2630","#28323E","#435063","#F1F5FC","#B7C2D2","#9EC0F6"),
        (_,true) => new("#EEF0FA","#F8F8FF","#FFFFFF","#EBEDFA","#CDCFE7","#202440","#535A79","#49419C"),
        _ => new("#111321","#191D33","#232740","#303654","#484E70","#F5F4FF","#B7BED9","#BAB2FF")
    };

    static string Tint(string from,string to,double amount)
    {
        var x=Colour(from);var y=Colour(to);
        int C(int a,int b)=>(int)Math.Round(a+(b-a)*amount);
        return $"#{C(x.R,y.R):X2}{C(x.G,y.G):X2}{C(x.B,y.B):X2}";
    }
    static double Contrast(string a,string b)
    {
        static double L(string hex)
        {
            var c=Colour(hex);
            static double F(byte b) { double x=b/255d;return x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4); }
            return .2126*F(c.R)+.7152*F(c.G)+.0722*F(c.B);
        }
        double x=L(a), y=L(b);
        return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);
    }
    WorkspacePalette PaletteFromTheme()
    {
        string raw = AppearanceStyle.S("workspaceThemeBackground");
        if(!ValidColor(raw))raw = light?"#ECEFF4":"#211823";
        var baseColor=Tint(raw,light?"#FFFFFF":"#08080D",light ? .72 : .74);
        var surface=Tint(baseColor,"#FFFFFF",light ? .40 : .07);
        var elevated=Tint(baseColor,light?raw:"#FFFFFF",light ? .18 : .12);
        var rail=Tint(raw,"#08080C",.74);
        var text=AppearanceStyle.S("workspaceThemeForeground");
        if(!ValidColor(text)||new[]{baseColor,surface,elevated}.Any(bg=>Contrast(text,bg)<4.5))
            text=light?"#211722":"#FFF4FA";
        var muted=Tint(text,baseColor,.21);
        if(new[]{baseColor,surface,elevated}.Any(bg=>Contrast(muted,bg)<4.5))muted=text;
        return new(baseColor,rail,surface,elevated,Tint(baseColor,text,.28),text,muted,AccentPreference);
    }
    string WorkspaceDensity => AppearanceStyle.S("workspaceDensity","comfortable") switch {"compact"=>"compact","wide"=>"wide",_=>"comfortable"};
    string WorkspaceIconColor => AppearanceStyle.S("workspaceIconColor","theme") switch {"accent"=>"accent","monochrome"=>"monochrome",_=>"theme"};
    string WorkspaceButtonShape => AppearanceStyle.S("workspaceButtonShape","rounded") switch {"pill"=>"pill","soft"=>"soft",_=>"rounded"};
    int WorkspaceGlass => S.B("accessContrast") ? 100 : Math.Clamp(AppearanceStyle.I("workspaceGlass",PaletteId=="glass"?88:96),80,100);
    int WorkspaceIconSize => Math.Clamp(AppearanceStyle.I("workspaceIconSize",100),85,130);
    bool WorkspaceGlow => !S.B("accessContrast") && AppearanceStyle.B("workspaceGlow",true);
    string WorkspaceNeonColor=>VisualDesignLogic.NeonColor(AppearanceStyle.S("workspaceGlowColor","palette"),WorkspacePrimaryFill);
    double WorkspaceNeonStrength=>VisualDesignLogic.NeonStrength(WorkspaceGlow,AppearanceStyle.I("workspaceGlowIntensity",50),
        light,vm.Safe||vm.Active is "gaming" or "battery"||S.S("quality")=="low"||AdaptiveMotionReduced||
        ReadCaptionHighContrast()!=false);
    // Use a cached effective value while painting the numerous regular
    // controls; only the navigation compositor owns a blurred shadow.
    double neonPolicyStrength;
    string neonPolicyColor="#5CC8FF";
    string NeonEdge(string normal,double amount=.55)=>neonPolicyStrength>0&&ValidColor(normal)
        ?Tint(normal,neonPolicyColor,Math.Clamp(neonPolicyStrength*amount,0,1)):normal;
    void RefreshNeonPolicy(bool position=true)
    {
        neonPolicyStrength=WorkspaceNeonStrength;
        neonPolicyColor=WorkspaceNeonColor;
        if(position)
        {
            PositionNavigationWave();
            if(navigationSelected!=null)
                navigationSelected.BorderBrush=Brush(NeonEdge(RailHighlight,.7),
                    neonPolicyStrength>0?(byte)220:S.B("accessContrast")?(byte)155:(byte)100);
            if(neonHomeFrame is {IsLoaded:true}&&vm.Page=="home")
                neonHomeFrame.BorderBrush=Brush(NeonEdge(border,.82));
        }
    }
    bool WorkspaceGradients => !S.B("accessContrast") && AppearanceStyle.B("workspaceGradients",true);
    double ContentInset => WorkspaceDensity switch {"compact"=>12,"wide"=>root.ActualWidth>=1200?28:16,_=>root.ActualWidth>=1200?22:16};
    double WorkspaceButtonRadius => WorkspaceButtonShape switch {"pill"=>25,"soft"=>9,_=>14};
    double WorkspaceTileRadius => VisualDesignLogic.CardRadius(AppearanceStyle.S("workspaceCardRadius","inherit"),WorkspaceButtonShape=="soft"?10:(PaletteId=="glass"?20:17));
    int WorkspaceContentSpacing => VisualDesignLogic.Spacing(AppearanceStyle.S("workspaceSpacing","auto"),WorkspaceDensity=="compact"?8:14);
    double WorkspaceSectionSpacing => AppearanceStyle.S("workspaceSpacing","auto")=="auto"
        ? (WorkspaceDensity=="compact"?9:WorkspaceDensity=="wide"?15:12):WorkspaceContentSpacing;
    double WorkspaceCardPadding(double padding)
    {
        double density=WorkspaceDensity=="compact"?Math.Max(6,padding-4):WorkspaceDensity=="wide"?padding+3:padding;
        return AppearanceStyle.S("workspaceSpacing","auto") switch{"tight"=>Math.Max(6,density-3),"relaxed"=>density+4,_=>density};
    }
    string RailIconInk => WorkspaceIconColor=="accent" && Contrast(RailHighlight,RailBase)>=4.5?RailHighlight:"#F2F6FC";
    string IconInk(string background, string fallback)
    {
        if(WorkspaceIconColor=="accent" && Contrast(WorkspaceAccent,background)>=4.5)return WorkspaceAccent;
        if(WorkspaceIconColor=="monochrome")return OnFill(background);
        return fallback;
    }
    Brush WorkspaceSurfaceBrush()
    {
        // Local alpha composition inside the stable workspace. This is
        // simulated glass layering, never a claim of OS desktop blur.
        var alpha=(byte)Math.Round(255*WorkspaceGlass/100d);
        string start=adaptivePaint is {Tinted:true} adapted?adapted.Start:surface;
        if(!WorkspaceGradients)return Brush(start,alpha);
        var tint=adaptivePaint is {Tinted:true} gradient?gradient.End:Tint(surface,elevated,PaletteId=="glass"?.40:.24);
        var fill=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,1)};
        if(PaletteId=="glass" && !light && adaptivePaint is not {Tinted:true})
        {
            fill.GradientStops.Add(new GradientStop{Offset=0,Color=Colour(Tint(start,"#5CC8FF",.06),alpha)});
            fill.GradientStops.Add(new GradientStop{Offset=0.55,Color=Colour(start,alpha)});
            fill.GradientStops.Add(new GradientStop{Offset=1,Color=Colour(Tint(tint,"#8B7BFF",.05),alpha)});
            return fill;
        }
        fill.GradientStops.Add(new GradientStop{Offset=0,Color=Colour(start,alpha)});
        fill.GradientStops.Add(new GradientStop{Offset=1,Color=Colour(tint,alpha)});
        return fill;
    }
    static readonly string[] PaletteIds = ["glass",LimeTheme.Palette,"graphite","garnet","cocoa","indigo","lagoon","clay","ink","theme"];
    static readonly string[] ArabicFontIds = ["harmattan","segoe","naskh","ruqah","thuluth"];
    static readonly Lazy<HashSet<string>> FontRegistryNames=new(() =>
    {
        var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var store in new[]{Registry.CurrentUser,Registry.LocalMachine})
        {
            try
            {
                using var key=store.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts");
                if(key==null)continue;
                foreach(var entry in key.GetValueNames())
                {
                    var family=entry.Split(" (",2,StringSplitOptions.None)[0].Trim();
                    result.Add(family);
                }
            }
            catch { /* Read-only discovery is optional; use the bundled fallback. */ }
        }
        return result;
    });
    static string? InstalledArabicFamily(string id)
    {
        if(id=="harmattan")return "Harmattan";
        if(id=="segoe")return "Segoe UI";
        (string family,string[] variants)[] choices=id switch
        {
            "naskh" => [("Noto Naskh Arabic",["Noto Naskh Arabic","Noto Naskh Arabic Regular"])],
            "ruqah" => [("Aref Ruqaa",["Aref Ruqaa","Aref Ruqaa Regular"]),("Ruqaa",["Ruqaa","Ruqaa Regular"])],
            "thuluth" => [("Diwan Thuluth",["Diwan Thuluth","Diwan Thuluth Regular"]),("Thuluth",["Thuluth","Thuluth Regular"])],
            _ => []
        };
        foreach(var (family,variants) in choices)
            if(variants.Any(FontRegistryNames.Value.Contains))return family;
        return null;
    }
    const string BundledArabicRegular="ms-appx:///Assets/Fonts/Harmattan-Regular.ttf#Harmattan";
    const string BundledArabicBold="ms-appx:///Assets/Fonts/Harmattan-Bold.ttf#Harmattan";
    static readonly FontFamily LatinUiFont=new("Segoe UI");
    static readonly FontFamily ArabicRegular=new(BundledArabicRegular+", Segoe UI");
    static readonly FontFamily ArabicBold=new(BundledArabicBold+", Segoe UI");
    readonly Dictionary<string,FontFamily> selectedFonts=new(StringComparer.Ordinal);
    FontFamily ReadingFont(bool bold, bool heading=false)
    {
        if(!Ar)return LatinUiFont;
        var id=AppearanceStyle.S("arabicTypeface","harmattan");
        // The two decorative choices are deliberately limited to display headings.
        if(id is "ruqah" or "thuluth" && !heading)return bold?ArabicBold:ArabicRegular;
        var family=InstalledArabicFamily(id);
        if(family is null or "Harmattan")return bold?ArabicBold:ArabicRegular;
        if(family=="Segoe UI")return LatinUiFont;
        if(!selectedFonts.TryGetValue(family,out var font))
            selectedFonts[family]=font=new FontFamily(family+", "+BundledArabicRegular+", Segoe UI");
        return font;
    }
    FontFamily PreviewArabicHeadingFont(string id)
    {
        var family=InstalledArabicFamily(id);
        if(family is null or "Harmattan")return ArabicBold;
        if(family=="Segoe UI")return LatinUiFont;
        string key=family+"|heading";
        if(!selectedFonts.TryGetValue(key,out var selected))
            selectedFonts[key]=selected=new FontFamily(family+", "+BundledArabicBold+", Segoe UI");
        return selected;
    }
    void WorkspacePaletteOptions(StackPanel panel, Obj draft)
    {
        var names=Ar?new[]{"زجاج أوزن","أوزن ليموني","جرافيت وليموني","عنّابي","كاكاو","نيلي","فيروزي","طيني","حبري","ثيم الواجهة المطبّق"}:new[]{"Ouzen Glass","Ouzen Lime","Graphite & Lime","Garnet","Cocoa","Indigo","Lagoon","Clay","Ink","Applied interface theme"};
        var part=Select(panel,L("Interface palette","ألوان الواجهة"),names,Array.IndexOf(PaletteIds,draft.S("workspacePalette",DefaultWorkspacePalette)),i=>
        {
            var prior=draft.S("workspacePalette",DefaultWorkspacePalette);
            var selected=PaletteIds[i];
            var priorAccent=draft.S("accent",LimeTheme.FollowPalette);
            var selectedAccent=LimeTheme.AccentOnPalette(prior,selected,priorAccent);
            draft["workspacePalette"]=selected;
            if(!string.Equals(priorAccent,selectedAccent,StringComparison.Ordinal))
            {
                draft["accent"]=selectedAccent;
                appearanceHexInput=selectedAccent;
            }
            QueueAppearancePreview();
        });
        var samples=Row(6);
        foreach(var color in new[]{"#5CC8FF",LimeTheme.Accent,"#E9FF53","#A33359","#914B24","#49419C","#06666A","#9A442A","#355989"})
            samples.Children.Add(new Border{ Width=18,Height=8,CornerRadius=new(4),Background=Brush(color) });
        panel.Children.Add(samples);
        AutomationProperties.SetName(part,L("Interface palette","ألوان الواجهة"));
        AutomationProperties.SetAutomationId(part,"Ouzen.Appearance.Palette");
    }
    void WorkspaceTypographyOptions(StackPanel panel,Obj draft)
    {
        var fonts=Ar?new[]{"حرمتان (مضمّن)","Segoe UI (النظام)","نسخ نوتو","رقعة (للعناوين)","ثلث (للعناوين)"}
            :new[]{"Harmattan (bundled)","Segoe UI (system)","Noto Naskh","Ruq’ah (headings)","Thuluth (headings)"};
        for(int i=2;i<fonts.Length;i++)
            if(InstalledArabicFamily(ArabicFontIds[i])==null)fonts[i]+=L(" · not installed"," · غير مثبّت");
        var selected=draft.S("arabicTypeface","harmattan");
        var preview=Txt("أوزن لسطح المكتب",22,true,fg,true);
        void Preview(string id)
        {
            preview.FlowDirection=FlowDirection.RightToLeft;
            preview.FontFamily=PreviewArabicHeadingFont(id);
        }
        var combo=Select(panel,L("Arabic typeface","الخط العربي"),fonts,Array.IndexOf(ArabicFontIds,selected));
        AutomationProperties.SetAutomationId(combo,"Ouzen.Appearance.ArabicFont");
        var status=Hint("");
        combo.SelectionChanged+=(_,_)=>
        {
            if(combo.SelectedIndex<0)return;
            var id=ArabicFontIds[combo.SelectedIndex];
            if(InstalledArabicFamily(id)==null)
            {
                status.Text=L("This font is not installed. The saved typeface is unchanged.","هذا الخط غير مثبّت. لم يتغيّر اختيار الخط المحفوظ.");
                return;
            }
            draft["arabicTypeface"]=id;
            Preview(id);
            status.Text=id is "ruqah" or "thuluth"
                ?L("Applies to Arabic headings; menus and controls stay readable.","ينطبق على العناوين العربية؛ تبقى القوائم والأزرار بخط مقروء.")
                :"";
            QueueAppearancePreview();
        };
        Preview(selected);
        panel.Children.Add(Box(preview,10));
        panel.Children.Add(status);
    }
    void WorkspaceGlassOption(StackPanel panel,Obj draft)
    {
        var glass=Select(panel,L("Interface glass","زجاجية الواجهة"),Ar?
            new[]{"زجاجية واضحة · 80%","زجاجية متوازنة · 88%","زجاجية خفيفة · 96%","عادية · 100%"}:
            new[]{"More glass · 80%","Balanced glass · 88%","Soft glass · 96%","Solid · 100%"},
            Array.IndexOf(new[]{80,88,96,100},draft.I("workspaceGlass",draft.S("workspacePalette",DefaultWorkspacePalette)=="glass"?88:96)),i=>{
                draft["workspaceGlass"]=new[]{80,88,96,100}[i];QueueAppearancePreview();
            });
        AutomationProperties.SetAutomationId(glass,"Ouzen.Appearance.Glass");
        panel.Children.Add(Hint(L("Glass changes card translucency inside the app only, not the Windows desktop behind it.",
            "الزجاجية تغيّر شفافية البطاقات داخل التطبيق فقط، وليس سطح ويندوز خلفه.")));
        AdaptiveGlassOption(panel,draft);
    }
    void WorkspaceDetailOptions(StackPanel panel,Obj draft)
    {
        var density=Select(panel,L("Layout density","كثافة الواجهة"),Ar?new[]{"مضغوط","مريح","واسع"}:new[]{"Compact","Comfortable","Wide"},
            Array.IndexOf(new[]{"compact","comfortable","wide"},draft.S("workspaceDensity","comfortable")),i=>{
                draft["workspaceDensity"]=new[]{"compact","comfortable","wide"}[i];QueueAppearancePreview();
            });
        AutomationProperties.SetAutomationId(density,"Ouzen.Appearance.Density");
        var sizes=new[]{85,100,115,130};
        var iconScale=Select(panel,L("Icon size","حجم الأيقونات"),sizes.Select(x=>x+"%").ToArray(),Array.IndexOf(sizes,draft.I("workspaceIconSize",100)),i=>{
            draft["workspaceIconSize"]=sizes[i];QueueAppearancePreview();
        });
        AutomationProperties.SetAutomationId(iconScale,"Ouzen.Appearance.IconSize");
        var iconColor=Select(panel,L("Icon color","لون الأيقونات"),Ar?new[]{"حسب الثيم","لون التمييز","أحادي"}:new[]{"Match theme","Accent","Monochrome"},
            Array.IndexOf(new[]{"theme","accent","monochrome"},draft.S("workspaceIconColor","theme")),i=>{
                draft["workspaceIconColor"]=new[]{"theme","accent","monochrome"}[i];QueueAppearancePreview();
            });
        AutomationProperties.SetAutomationId(iconColor,"Ouzen.Appearance.IconColor");
        var buttonShape=Select(panel,L("Gallery and button corners","شكل أزرار المعرض والواجهة"),Ar?new[]{"مستدير","كبسولة","ناعم"}:new[]{"Rounded","Pill","Soft square"},
            Array.IndexOf(new[]{"rounded","pill","soft"},draft.S("workspaceButtonShape","rounded")),i=>{
                draft["workspaceButtonShape"]=new[]{"rounded","pill","soft"}[i];QueueAppearancePreview();
            });
        AutomationProperties.SetAutomationId(buttonShape,"Ouzen.Appearance.ButtonShape");
        string[] radiusIds=["inherit","square","rounded","soft"];
        var cardShape=Select(panel,L("Card corners","زوايا البطاقات"),Ar?new[]{"حسب الأزرار","شبه مربعة","مستديرة","مستديرة أكثر"}:new[]{"Match buttons","Soft square","Rounded","Extra rounded"},
            Array.IndexOf(radiusIds,draft.S("workspaceCardRadius","inherit")),i=>{draft["workspaceCardRadius"]=radiusIds[i];QueueAppearancePreview();});
        AutomationProperties.SetAutomationId(cardShape,"Ouzen.Appearance.CardCorners");
        string[] spaceIds=["auto","tight","regular","relaxed"];
        var spacing=Select(panel,L("Spacing between cards","المسافات بين البطاقات"),Ar?new[]{"حسب الكثافة","ضيقة","متوسطة","واسعة"}:new[]{"Match density","Tight","Regular","Relaxed"},
            Array.IndexOf(spaceIds,draft.S("workspaceSpacing","auto")),i=>{draft["workspaceSpacing"]=spaceIds[i];QueueAppearancePreview();});
        AutomationProperties.SetAutomationId(spacing,"Ouzen.Appearance.CardSpacing");
        var glow=Toggle(panel,L("Subtle selected highlight","توهج خفيف للتحديد"),draft.B("workspaceGlow",true),value=>{if(!rendering){draft["workspaceGlow"]=value;QueueAppearancePreview();}});
        AutomationProperties.SetAutomationId(glow,"Ouzen.Appearance.Glow");
        string[] neonIds=["palette","lime","blue","violet","teal"];
        var neonColor=Select(panel,L("Neon glow color","لون إضاءة النيون"),
            Ar?new[]{"حسب لون الثيم","ليموني","أزرق كهربائي","بنفسجي","فيروزي"}:
                new[]{"Match theme","Lime","Electric blue","Violet","Teal"},
            Array.IndexOf(neonIds,draft.S("workspaceGlowColor","palette")),
            i=>{draft["workspaceGlowColor"]=neonIds[i];QueueAppearancePreview();});
        AutomationProperties.SetAutomationId(neonColor,"Ouzen.Appearance.Glow.Color");
        bool adjustingNeon=false;
        var intensity=RangeControl(panel,L("Neon intensity","شدة إضاءة النيون"),draft,
            "workspaceGlowIntensity",50,0,100,"%",_=>{if(!adjustingNeon)QueueAppearancePreview();});
        AutomationProperties.SetAutomationId(intensity,"Ouzen.Appearance.Glow.Intensity");
        intensity.AddHandler(UIElement.PointerPressedEvent,new Microsoft.UI.Xaml.Input.PointerEventHandler((_,_)=>adjustingNeon=true),true);
        void FinishNeon(){adjustingNeon=false;QueueAppearancePreview();}
        intensity.AddHandler(UIElement.PointerReleasedEvent,new Microsoft.UI.Xaml.Input.PointerEventHandler((_,_)=>FinishNeon()),true);
        intensity.PointerCaptureLost+=(_,_)=>FinishNeon();
        intensity.LostFocus+=(_,_)=>FinishNeon();
        intensity.AddHandler(UIElement.KeyUpEvent,new Microsoft.UI.Xaml.Input.KeyEventHandler((_,_)=>FinishNeon()),true);
        panel.Children.Add(Hint(L("The glow color is independent of your theme accent, Windows and individually customized widgets. Set intensity to zero or turn the highlight off for no glow. High contrast and resource-saving modes suppress the effect.",
            "لون التوهج مستقل عن لون تمييز الثيم وويندوز والويدجت المخصّصة. اضبط الشدة على صفر أو أوقف التوهج لإلغائه. يُعطّل التأثير في التباين العالي وأوضاع توفير الموارد.")));
        neonStatus=Hint("");
        AutomationProperties.SetAutomationId(neonStatus,"Ouzen.Appearance.Glow.State");
        panel.Children.Add(neonStatus);
        SyncNeonStatus();
        var gradients=Toggle(panel,L("Quiet gradients","تدرجات هادئة"),draft.B("workspaceGradients",true),value=>{if(!rendering){draft["workspaceGradients"]=value;QueueAppearancePreview();}});
        AutomationProperties.SetAutomationId(gradients,"Ouzen.Appearance.Gradients");

        var sounds=Toggle(panel,L("Interface sounds (off by default)","أصوات الواجهة (مطفأة افتراضيًا)"),draft.B("uiSounds"),value=>
        {
            if(rendering)return;
            draft["uiSounds"]=value;
            QueueAppearancePreview();
        });
        AutomationProperties.SetAutomationId(sounds,"Ouzen.Appearance.Sounds");
    }
}
