namespace Ouzen;

internal sealed partial class MainWindow
{
    int SectionColumns(double available,double minimum,int max,double gap=12)
        => Math.Clamp((int)Math.Floor((Math.Max(0,available)+gap)/(minimum*zoom+gap)),1,max);

    Border SectionIcon(string code,double size=36,string? tone=null)
    {
        // Native glyphs and the current palette, not hard-coded white-on-lime.
        var ink=tone??WorkspaceAccent;
        return new Border{Width=size,Height=size,CornerRadius=new(WorkspaceTileRadius*.65),
            Background=Brush(elevated),BorderBrush=Brush(border),BorderThickness=new(1),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Child=Symbol(code,size*.48,IconInk(elevated,ink)),IsHitTestVisible=false};
    }

    Grid SectionHeader(string title,string code,double titleSize=16)
    {
        var titleBlock=Txt(title,titleSize,true,fg,true);
        var row=Pair(titleBlock,SectionIcon(code),9);
        row.FlowDirection=Reading;
        return row;
    }

    // These smaller controls carry the existing command and automation name,
    // but let their text wrap rather than shrink/truncate at a narrow width.
    Button SectionStretchButton(Button button)
    {
        button.HorizontalAlignment=HorizontalAlignment.Stretch;
        button.HorizontalContentAlignment=HorizontalAlignment.Center;
        button.MinWidth=0;
        if(button.Content is string label)
        {
            button.Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,
                TextAlignment=TextAlignment.Center,FontFamily=StrongFont,FontSize=14*zoom,
                Foreground=button.Foreground,FlowDirection=Reading};
            Tip(button,label);
        }
        return button;
    }
}
