namespace Ouzen;

internal sealed partial class MainWindow
{
    static LinearGradientBrush WorkspaceVeil(string first,string last)
    {
        var fill=new LinearGradientBrush { StartPoint=new(0,0),EndPoint=new(1,1) };
        fill.GradientStops.Add(new GradientStop { Offset=0,Color=Colour(first) });
        fill.GradientStops.Add(new GradientStop { Offset=1,Color=Colour(last) });
        return fill;
    }
    Brush RailSelection(bool rtl)
    {
        if(!WorkspaceGradients)return Brush(RailHighlight);
        var fill=new LinearGradientBrush{StartPoint=new(rtl?1:0,.35),EndPoint=new(rtl?0:1,.65)};
        // Solid reference-like acid fill with a quiet tonal edge only.
        fill.GradientStops.Add(new GradientStop{Offset=0,Color=Colour(RailHighlight)});
        fill.GradientStops.Add(new GradientStop{Offset=1,Color=Colour(Tint(RailHighlight,"#FFFFFF",.09))});
        return fill;
    }
    void DrawWorkspaceIdentity()
    {
        var (glyph, name, label) = vm.Page switch
        {
            "walls" => ("\uEB9F", L("Wallpapers", "الخلفيات"), L("Library and previews", "المكتبة والمعاينات")),
            "widgets" => ("\uECA5", L("Widgets", "الويدجت"), L("Browse and arrange", "تصفّح وترتيب")),
            "dock" => ("\uE7F4", L("Dock", "شريط التطبيقات"), L("Shortcuts and placement", "الاختصارات والموضع")),
            "groups" => ("\uE81E", L("Desktop Organization", "تنظيم سطح المكتب"), L("Groups and files", "المجموعات والملفات")),
            "themes" => ("\uE790", L("Themes", "الثيمات"), L("Palettes and presets", "الألوان والإعدادات الجاهزة")),
            "personal" => ("\uE771", L("Personalization", "التخصيص"), L("Make it yours", "اضبط المظهر بطريقتك")),
            "profiles" => ("\uE945", L("Smart Profiles", "الأوضاع الذكية"), L("Profiles and switching", "الأوضاع والتبديل")),
            "monitor" => ("\uE9D9", L("System Monitor", "مراقبة النظام"), L("Live resource usage", "استخدام الموارد مباشرة")),
            "settings" => ("\uE713", L("Settings", "الإعدادات"), L("Preferences and controls", "التفضيلات والتحكم")),
            "files" => ("\uE8B7", L("File Manager","مدير الملفات"), L("Local folders and previews","المجلدات المحلية والمعاينات")),
            "about" => ("\uE946", L("About", "حول البرنامج"), L("Version and credits", "الإصدار والحقوق")),
            _ => ("\uE80F", L("Home", "الرئيسية"), L("Desktop overview", "نظرة على سطح المكتب"))
        };
        // Reference uses a single typographic heading and quiet divider,
        // not two titles in a large secondary hero card.
        if(heading.Children.Count==0)
            heading.Children.Add(Txt(name,23,true,fg,true));
        heading.Children.Add(new Border{Height=1,Margin=new Thickness(0,0,0,2),
            Background=Brush(border),IsHitTestVisible=false});
        heading.Spacing=4;
    }

    static Grid SplitViewColumns(FrameworkElement left, FrameworkElement right, double fraction=.64, double gap=16)
    {
        var pair = Pair(left,right,gap);
        pair.FlowDirection = FlowDirection.LeftToRight;
        pair.ColumnDefinitions[0].Width = new GridLength(fraction,GridUnitType.Star);
        pair.ColumnDefinitions[1].Width = new GridLength(1-fraction,GridUnitType.Star);
        return pair;
    }
    Button Tile(string label, UIElement content, Action act, bool chosen=false,double pad=12)
    {
        var b=Act("",act);
        b.HorizontalAlignment=HorizontalAlignment.Stretch;
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.VerticalAlignment=VerticalAlignment.Stretch;
        b.VerticalContentAlignment=VerticalAlignment.Stretch;
        b.Padding=new Thickness(pad);
        b.CornerRadius=new(WorkspaceTileRadius);
        b.Background=chosen?Brush(elevated):WorkspaceSurfaceBrush();
        b.BorderBrush=Brush(chosen ? WorkspaceAccent : border);
        b.BorderThickness=new Thickness(chosen?2:1);
        b.Content=content;
        Tip(b,label);
        AttachCardHover(b);
        return b;
    }
    FontIcon Symbol(string icon,double size=23,string? color=null)
    {
        var glyph=Glyph(icon,size);
        glyph.Foreground=Brush(color??IconInk(surface,fg));
        glyph.VerticalAlignment=VerticalAlignment.Center;
        glyph.HorizontalAlignment=HorizontalAlignment.Center;
        return glyph;
    }
    TextBlock CenterLabel(string label, double size=14, bool bold=false, string? color=null)
    {
        var t=Txt(label,size,bold,color);
        t.TextAlignment=TextAlignment.Center;
        t.HorizontalAlignment=HorizontalAlignment.Stretch;
        return t;
    }
    Border CheckMark()
    {
        return new Border {Width=26,Height=26,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Right,
            Margin=new(9),CornerRadius=new(15),Background=Brush(WorkspaceAccent),Child=Symbol("\uE73E",13,OnFill(WorkspaceAccent)),IsHitTestVisible=false};
    }
    FrameworkElement FilterBar(string[] names,int active,Action<int> choose,bool prominent=false,string[]? automationIds=null)
    {
        var strip=Strip(names.Select((name,i)=>{
            var button=Act(name,()=>{scroll.ChangeView(null,0,null,true);choose(i);},active==i);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button,name);
            if(automationIds!=null&&i<automationIds.Length)
            {
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button,automationIds[i]);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(button,active==i?L("Selected","محدد"):"");
            }
            if(prominent)
            {
                button.MinHeight=45;
                button.Padding=WorkspaceDensity=="compact"?new Thickness(11,4,11,4):new Thickness(16,6,16,7);
                button.CornerRadius=new(WorkspaceButtonRadius);
                button.FontSize=19*zoom;
                button.BorderThickness=new Thickness(active==i?2:1);
                button.BorderBrush=Brush(active==i?WorkspaceAccent:border);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(button,active==i?L("Selected","محدد"):"");
            }
            return button;
        }).ToArray());
        if(prominent)strip.FlowDirection=Reading;
        return strip;
    }
    Slider RangeControl(StackPanel panel, string title, Obj data, string key, int value, int min, int max, string suffix, Action<int>? update=null)
    {
        var number = Txt("",13,true,muted);
        var slider = new Slider { Minimum=min, Maximum=max, Value=Math.Clamp(data.I(key,value),min,max),
            StepFrequency=1, Height=32, FlowDirection=FlowDirection.LeftToRight };
        number.Text=((int)slider.Value)+suffix;
        Tip(slider,title);
        slider.ValueChanged+=(_,e)=>{
            int n=(int)Math.Round(e.NewValue);
            number.Text=n+suffix;
            data[key]=n;
            update?.Invoke(n);
        };
        var row=Stack(2);
        row.Children.Add(Pair(Txt(title,14),number));
        row.Children.Add(slider);
        panel.Children.Add(row);
        return slider;
    }
    void ColorChoices(StackPanel p,string title,Obj o,string key,string fallback)
    {
        var hex = new TextBox {Text=o.S(key,fallback),Width=99,MaxLength=7,FlowDirection=FlowDirection.LeftToRight};
        var chip=new Border { Width=26,Height=26,CornerRadius=new(6),Background=Brush(hex.Text),BorderThickness=new(1),BorderBrush=Brush(border)};
        var row=Row(8);
        row.Children.Add(chip);
        row.Children.Add(hex);
        var picker = new ColorPicker {IsAlphaEnabled=false,IsColorChannelTextInputVisible=false,IsHexInputVisible=true,
            Color=Colour(hex.Text), Width=245 };
        var btn=MakeButton("",false,null);
        btn.Padding=new Thickness(3);
        btn.Content=Symbol("\uE790",15);
        btn.Flyout=new Flyout {Content=picker};
        Tip(btn,title);
        row.Children.Add(btn);
        hex.TextChanged+=(_,_)=>{if(ValidColor(hex.Text)){o[key]=hex.Text;chip.Background=Brush(hex.Text);} };
        picker.ColorChanged+=(_,e)=>hex.Text=$"#{e.NewColor.R:X2}{e.NewColor.G:X2}{e.NewColor.B:X2}";
        p.Children.Add(Pair(Txt(title,13,false,null,true),row,5));
    }
    string DesktopImage(Obj? display=null)
    {
        display??=vm.Displays.OfType<Obj>().FirstOrDefault(d=>d.B("primary"));
        var walls=S.O("walls");
        var current=walls.O(display.S("id"));
        if(current.Count==0) current=walls.O("*");
        var path=current.S("source",current.S("path"));
        var media=db.All(exactPath:path).FirstOrDefault();
        if(media!=null && media.Type!="image" && File.Exists(media.Cover)) return media.Cover;
        if(File.Exists(path)&&Wall.Kind(path)=="image")return path;
        return "";
    }
    void JumpTop(){var started=Stopwatch.GetTimestamp();scroll.ChangeView(null,0,null,true);Draw();Transition(started);}
    void SideMenu(string[] ids, string[] names, string[] glyphs)
    {
        var menu=Find<StackPanel>("Subnav");
        var panel=Find<ScrollViewer>("Subrail");
        var automationIds=ids.Select(id=>(vm.Page=="settings"?"Ouzen.Settings.Tab.":"Ouzen.Section."+vm.Page+".")+id).ToArray();
        if(root.ActualWidth-RailWidth<710)
        {
            heading.Children.Add(FilterBar(names,Array.IndexOf(ids,tab),i=>{tab=ids[i];JumpTop();},automationIds:automationIds));
            return;
        }
        panel.Background=Brush(surface);
        panel.Width=Math.Clamp(root.ActualWidth*.155,180,236);
        panel.Visibility=Visibility.Visible;
        for(int i=0;i<ids.Length;i++)
        {
            string id=ids[i];
            var b=Act(names[i],()=>{tab=id;JumpTop();},id==tab,glyphs[i]);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
            b.HorizontalAlignment=HorizontalAlignment.Stretch;
            b.Height=44;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(b,automationIds[i]);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(b,id==tab?L("Selected","محدد"):"");
            if(id!=tab){ b.BorderThickness=new Thickness(0); b.Background=Brush(surface); }
            menu.Children.Add(b);
        }
    }
}
