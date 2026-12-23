namespace Ouzen;

internal sealed partial class MainWindow
{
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
        b.CornerRadius=new(11);
        b.Background=Brush(chosen ? (light?"#DEEBFF":"#172C4F") : surface);
        b.BorderBrush=Brush(chosen?accent:border);
        b.BorderThickness=new Thickness(chosen?2:1);
        b.Content=content;
        Tip(b,label);
        return b;
    }
    FontIcon Symbol(string icon,double size=23,string? color=null)
    {
        var glyph=Glyph(icon,size);
        glyph.Foreground=Brush(color??fg);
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
            Margin=new(9),CornerRadius=new(15),Background=Brush(accent),Child=Symbol("\uE73E",13,"#FFFFFF"),IsHitTestVisible=false};
    }
    FrameworkElement FilterBar(string[] names,int active,Action<int> choose)
    {
        return Strip(names.Select((name,i)=>Act(name,()=>{scroll.ChangeView(null,0,null,true);choose(i);},active==i)).ToArray());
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
        var path=current.S("source",current.S("path",display.S("current")));
        var media=vm.Walls.FirstOrDefault(x=>x.Path==path);
        if(media!=null && media.Type!="image" && File.Exists(media.Cover)) return media.Cover;
        if(File.Exists(path)&&Wall.Kind(path)=="image")return path;
        return Path.Combine(Library.Assets,"Wallpapers","Mountain Lake.png");
    }
    static string CoverPath(string name) => Path.Combine(Library.Assets,"Covers",name+".jpg");
    static string Artwork(string name) => Path.Combine(Library.Assets,"Themes",name+".jpg");
    void JumpTop(){scroll.ChangeView(null,0,null,true);Draw();}
    void SideMenu(string[] ids, string[] names, string[] glyphs)
    {
        var menu=Find<StackPanel>("Subnav");
        var panel=Find<ScrollViewer>("Subrail");
        if(root.ActualWidth-RailWidth<710)
        {
            heading.Children.Add(FilterBar(names,Array.IndexOf(ids,tab),i=>{tab=ids[i];JumpTop();}));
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
            if(id!=tab){ b.BorderThickness=new Thickness(0); b.Background=Brush(surface); }
            menu.Children.Add(b);
        }
    }
}
