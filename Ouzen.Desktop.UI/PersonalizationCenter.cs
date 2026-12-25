using Microsoft.UI.Xaml.Automation;

namespace Ouzen;

internal sealed partial class MainWindow
{
    void OpenAppearanceCenter(Obj? theme=null)
    {
        // Validate package input before navigating. This route does not use
        // ApplyTheme (which can explicitly recolor native panels).
        var next=theme==null?null:PersonalizationPreviewLogic.StageTheme(CopyAppearance(S),theme);
        if(theme!=null&&next==null)
        {Warn(L("This theme has invalid interface colors.","ألوان واجهة هذا الثيم غير صالحة."));return;}
        if(!ready||busy||closed||modal)return;
        if(vm.Page!="settings")Go("settings");
        if(vm.Page!="settings")return;
        tab="appearance";
        // Establish the normal unsaved preview baseline, then stage the theme.
        MaintainAppearanceSession();
        if(next!=null)
        {
            appearanceDraft=next;
            appearanceHexInput=next.S("accent","#287EFF");
        }
        JumpTop();
    }

    void PersonalizationCenterPreview(StackPanel panel)
    {
        var preview=Stack(10);
        preview.FlowDirection=Reading;
        var mode=light?L("Light","فاتح"):L("Dark","داكن");
        var status=Txt(L("Interface and widget design preview","معاينة الواجهة وتصميم الويدجت"),18,true,fg,true);
        AutomationProperties.SetAutomationId(status,"Ouzen.Appearance.Center");
        preview.Children.Add(status);
        preview.Children.Add(Hint(L("The current window follows the preview. These illustrative widget cards show the same palette and typography, not changes to your desktop widgets.",
            "تتبع النافذة الحالية المعاينة. تُظهر نماذج الويدجت التوضيحية نفس الألوان والخطوط، ولا تغيّر ويدجت سطح المكتب لديك.")));

        var identity=Pair(Txt(L("Workspace","مساحة العمل")+" · "+mode,14,true,fg,true),
            new Border{Background=Brush(WorkspacePrimaryFill),CornerRadius=new(9),Padding=new(10,3,10,3),
                Child=Txt(L("Preview","معاينة"),12,true,OnFill(WorkspacePrimaryFill))},8);
        var demo=Stack(10);
        demo.Children.Add(identity);
        // A true contrast-aware swatch uses the same brushes, font preference,
        // and corner radius as main controls. No live metrics or fake values.
        var sample=Txt("أوزن لسطح المكتب",22,true,fg,true);
        sample.FlowDirection=FlowDirection.RightToLeft;
        sample.FontFamily=PreviewArabicHeadingFont(AppearanceStyle.S("arabicTypeface","harmattan"));
        AutomationProperties.SetAutomationId(sample,"Ouzen.Appearance.FontSpecimen");
        demo.Children.Add(sample);
        demo.Children.Add(Txt(L("Arrange your desktop, your way.","نظّم سطح مكتبك بالطريقة التي تناسبك."),14,false,muted,true));
        var colors=Row(8);
        foreach(var color in new[]{Palette.Background,surface,elevated,WorkspacePrimaryFill,fg})
            colors.Children.Add(new Border{Width=25,Height=18,CornerRadius=new(6),Background=Brush(color),
                BorderBrush=Brush(border),BorderThickness=new(1)});
        demo.Children.Add(colors);
        var accentChip=Txt(WorkspacePrimaryFill.ToUpperInvariant(),13,true,fg);
        AutomationProperties.SetAutomationId(accentChip,"Ouzen.Appearance.PreviewAccent");
        AutomationProperties.SetName(accentChip,WorkspacePrimaryFill.ToUpperInvariant());
        demo.Children.Add(accentChip);

        // A miniature working-style specimen updates with the live draft.
        // Its UI is illustrative, intentionally non-interactive; it never
        // duplicates navigation or writes real desktop/widget preferences.
        var mini=Stack(Math.Clamp(WorkspaceContentSpacing*.48,4,11));
        mini.FlowDirection=Reading;
        var miniatureCards=new[]{L("Widgets","الويدجت"),L("Files","الملفات")}.Select(label=>
        {
            var block=Stack(4);
            block.Children.Add(Txt(label,11,true,fg));
            block.Children.Add(new Border{Height=5,Width=30,HorizontalAlignment=HorizontalAlignment.Left,
                CornerRadius=new(3),Background=Brush(WorkspacePrimaryFill)});
            return (UIElement)new Border{Child=block,Background=WorkspaceSurfaceBrush(),BorderThickness=new(1),BorderBrush=Brush(border),
                CornerRadius=new(Math.Min(16,WorkspaceTileRadius*.7)),Padding=new Thickness(8)};
        });
        mini.Children.Add(Across(miniatureCards,2,Math.Clamp(WorkspaceContentSpacing*.5,4,10)));
        var miniRail=Row(5);
        foreach(var (glyph,selected) in new[]{("\uE80F",true),("\uEB9F",false),("\uECA5",false),("\uE713",false)})
        {
            string fill=selected?WorkspacePrimaryFill:RailBase;
            miniRail.Children.Add(new Border{Width=26,Height=22,CornerRadius=new(Math.Min(11,WorkspaceButtonRadius)),
                Background=Brush(fill),Child=Symbol(glyph,11,selected?OnFill(fill):RailIconInk)});
        }
        var miniSearch=new Border{Background=Brush(elevated),BorderBrush=Brush(border),BorderThickness=new(1),
            CornerRadius=new(Math.Min(12,WorkspaceButtonRadius)),Padding=new Thickness(6,2,6,2),
            Child=Pair(Txt(L("Search","البحث"),10,false,muted),Symbol("\uE721",11,muted),4)};
        mini.Children.Add(new Border{Background=Brush(RailBase),BorderBrush=Brush(border),BorderThickness=new(1),
            CornerRadius=new(Math.Min(16,WorkspaceTileRadius)),Padding=new Thickness(6,4,6,4),
            Child=Pair(miniRail,miniSearch,6)});
        var miniRoot=new Border{Child=mini,Background=PaletteId=="glass"&&!light?Brush("#0E1522",220):Brush(Palette.Background),BorderBrush=Brush(border),
            BorderThickness=new(1),CornerRadius=new(Math.Min(18,WorkspaceTileRadius)),Padding=new Thickness(8),IsHitTestVisible=false};
        var miniatureTitle=Txt(L("Mini workspace preview","معاينة مصغّرة للواجهة"),13,true,fg,true);
        AutomationProperties.SetAutomationId(miniatureTitle,"Ouzen.Appearance.MiniWorkspace");
        AutomationProperties.SetName(miniatureTitle,miniatureTitle.Text);
        AutomationProperties.SetItemStatus(miniatureTitle,$"{WorkspaceTileRadius:0} DIP · {WorkspaceContentSpacing:0} DIP");
        demo.Children.Add(miniatureTitle);
        demo.Children.Add(miniRoot);

        FrameworkElement Mock(string title,string caption,string example,string glyph)
        {
            // This is illustrative only: these are not attached to native
            // widget windows, not connected to IPC and not persisted.
            var mock=Stack(5);
            var titleText=Txt(title,14,true,fg,true);
            AutomationProperties.SetAutomationId(titleText,"Ouzen.Appearance.WidgetMock."+ (glyph=="\uE823"?"Clock":"Focus"));
            mock.Children.Add(Pair(titleText,Symbol(glyph,19,IconInk(surface,fg))));
            mock.Children.Add(Txt(example,22,true,fg,true));
            mock.Children.Add(Txt(caption,12,false,muted,true));
            mock.Children.Add(new Border{Height=5,Width=48,
                HorizontalAlignment=HorizontalAlignment.Left,
                Background=Brush(WorkspacePrimaryFill),CornerRadius=new(3)});
            return Box(mock,12);
        }
        var cards=new UIElement[]{
            Mock(L("Clock","الساعة"),L("Example time","وقت توضيحي"),"12:45","\uE823"),
            Mock(L("Focus","التركيز"),L("Example timer","مؤقت توضيحي"),"25:00","\uE916")
        };
        var subrail=Find<ScrollViewer>("Subrail");
        double available=root.ActualWidth-RailWidth-ContentInset*2-36-
            (subrail.Visibility==Visibility.Visible?subrail.Width+16:0);
        var demonstrations=new List<UIElement>{Box(demo,12)};
        if(available>=780*zoom)demonstrations.AddRange(cards);
        else
        {
            var mocks=Across(cards,available<500*zoom && available>=390*zoom?2:1,8);
            demonstrations.Add(mocks);
        }
        preview.Children.Add(Across(demonstrations,available>=780*zoom?3:available>=500*zoom?2:1,8));
        var count=(S["widgets"] as Arr)?.Count??0;
        var unchanged=Hint(L($"{count} configured widgets · existing appearances stay unchanged.",
            $"{count} ويدجت مهيّأة · تبقى مظاهرها الحالية بلا تغيير."));
        AutomationProperties.SetAutomationId(unchanged,"Ouzen.Appearance.WidgetsUnchanged");
        preview.Children.Add(unchanged);
        if(timedAppearanceStyle!=null)
            preview.Children.Add(Hint(L("A scheduled appearance is active. Apply updates your manual preferences; leaving this page returns to the scheduled look.",
                "مظهر مجدول نشط. الاعتماد يحدّث تفضيلاتك اليدوية؛ وتعود الألوان المجدولة عند مغادرة الصفحة.")));
        var outer=Box(preview,16);
        outer.CornerRadius=new CornerRadius(Math.Max(20,WorkspaceTileRadius));
        panel.Children.Add(outer);
    }
}
