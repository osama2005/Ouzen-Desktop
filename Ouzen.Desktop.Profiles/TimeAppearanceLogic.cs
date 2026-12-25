using System.Text.Json.Nodes;
using System.IO;
namespace Ouzen;

internal static class TimeAppearanceLogic
{
    internal const string Key="timeAppearance";
    static bool Bool(JsonObject? o,string key,bool fallback) => o?[key] is JsonValue v&&v.TryGetValue<bool>(out var b)?b:fallback;
    static int Int(JsonObject? o,string key,int fallback) => o?[key] is JsonValue v&&v.TryGetValue<int>(out var n)?n:fallback;
    internal static string Text(JsonObject? o,string key) => o?[key] is JsonValue v&&v.TryGetValue<string>(out var s)?s??"":"";
    internal static string Phase(JsonObject state,int minute,bool safe=false)
    {
        if(safe||minute is <0 or >1439||!Bool(state,"automatic",true)||state[Key] is not JsonObject schedule||
            !Bool(schedule,"enabled",false))return "";
        int start=Int(schedule,"start",-1),end=Int(schedule,"end",-1);
        if(start is <0 or >1439||end is <0 or >1439||start==end)return "";
        return (start<end?minute>=start&&minute<end:minute>=start||minute<end)?"night":"day";
    }
    internal static bool Hex(string s)=>s.Length==7&&s[0]=='#'&&s.Skip(1).All(Uri.IsHexDigit);
    internal static JsonObject? ThemeSnapshot(JsonObject? theme)
    {
        string name=Text(theme,"name"),mode=Text(theme,"appearance"),bg=Text(theme,"bg"),fg=Text(theme,"fg"),accent=Text(theme,"accent");
        if(name.Length is <1 or >100||name.Any(char.IsControl)||mode is not ("light" or "dark" or "system")||!Hex(bg)||!Hex(fg)||!Hex(accent))return null;
        return new JsonObject{{"name",name},{"appearance",mode},{"bg",bg},{"fg",fg},{"accent",accent}};
    }
    internal static JsonObject Effective(JsonObject state,int minute,bool safe=false)
    {
        string phase=Phase(state,minute,safe);
        if(phase.Length==0||state[Key] is not JsonObject schedule||schedule[phase] is not JsonObject slot||
            ThemeSnapshot(slot["theme"] as JsonObject) is not JsonObject theme)return state;
        var next=(JsonObject)state.DeepClone();
        next["appearance"]=Text(theme,"appearance");next["accent"]=Text(theme,"accent");
        next["workspacePalette"]=LimeTheme.IsGlassPreset(theme)?LimeTheme.GlassPalette:LimeTheme.IsPreset(theme)?LimeTheme.Palette:"theme";next["workspaceThemeBackground"]=Text(theme,"bg");next["workspaceThemeForeground"]=Text(theme,"fg");
        return next;
    }
    internal static bool LocalStill(string path)
    {
        if(path.Length<4||!char.IsAsciiLetter(path[0])||path[1]!=':'||path[2]!='\\'||path.IndexOf(':',2)>=0||path.Any(char.IsControl)||
            !new[]{".png",".jpg",".jpeg",".bmp",".webp"}.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase))return false;
        try
        {
            if(!string.Equals(Path.GetFullPath(path),path,StringComparison.OrdinalIgnoreCase)||new DriveInfo(path[..3]).DriveType!=DriveType.Fixed)return false;
            // Check path components root-outward before touching a candidate file.
            var parent=Path.GetDirectoryName(path);
            if(parent==null)return false;
            var dirs=new Stack<string>();
            while(parent!=null&&parent.Length>3){dirs.Push(parent);parent=Path.GetDirectoryName(parent);}
            foreach(string dir in dirs)
            {
                var f=File.GetAttributes(dir);
                if(!f.HasFlag(System.IO.FileAttributes.Directory)||(f&(System.IO.FileAttributes.ReparsePoint|System.IO.FileAttributes.Offline))!=0)return false;
            }
            var attr=File.GetAttributes(path);
            return (attr&(System.IO.FileAttributes.ReparsePoint|System.IO.FileAttributes.Offline|System.IO.FileAttributes.Directory))==0;
        }
        catch(Exception e)when(e is IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException){return false;}
    }
}

internal static class WallpaperColorLogic
{
    internal readonly record struct Palette(string Background,string Foreground,string Accent,string Appearance);
    readonly record struct Color(int R,int G,int B)
    {
        internal string Hex=>$"#{R:X2}{G:X2}{B:X2}";
        internal double Lum=>.2126*Linear(R)+.7152*Linear(G)+.0722*Linear(B);
        internal double Saturation=>(Math.Max(R,Math.Max(G,B))-Math.Min(R,Math.Min(G,B)))/255d;
        static double Linear(int c){double n=c/255d;return n<=.04045?n/12.92:Math.Pow((n+.055)/1.055,2.4);}
        internal Color Mix(Color b,double t)=>new((int)Math.Round(R+(b.R-R)*t),(int)Math.Round(G+(b.G-G)*t),(int)Math.Round(B+(b.B-B)*t));
    }
    static readonly Color White=new(255,255,255),Black=new(0,0,0);
    static double Ratio(Color a,Color b)=>(Math.Max(a.Lum,b.Lum)+.05)/(Math.Min(a.Lum,b.Lum)+.05);
    internal static double Contrast(string a,string b)
    {
        if(!TimeAppearanceLogic.Hex(a)||!TimeAppearanceLogic.Hex(b))return 0;
        Color Parse(string s)=>new(Convert.ToInt32(s.Substring(1,2),16),Convert.ToInt32(s.Substring(3,2),16),Convert.ToInt32(s.Substring(5,2),16));
        return Ratio(Parse(a),Parse(b));
    }
    internal static Palette FromBgra(byte[] pixels)
    {
        if(pixels.Length<4||pixels.Length>64*64*4||pixels.Length%4!=0)throw new ArgumentException("Bounded BGRA sample required");
        var histogram=new Dictionary<int,(long r,long g,long b,int n)>();
        for(int i=0;i<pixels.Length;i+=4)
        {
            if(pixels[i+3]<128)continue;
            int r=pixels[i+2],g=pixels[i+1],b=pixels[i];
            int key=((r>>4)<<8)|((g>>4)<<4)|(b>>4);
            histogram.TryGetValue(key,out var old);
            histogram[key]=(old.r+r,old.g+g,old.b+b,old.n+1);
        }
        if(histogram.Count==0)throw new ArgumentException("No opaque pixels");
        var bins=histogram.OrderBy(x=>x.Key).Select(x=>(C:new Color((int)(x.Value.r/x.Value.n),(int)(x.Value.g/x.Value.n),(int)(x.Value.b/x.Value.n)),x.Value.n)).ToArray();
        var dominant=bins.OrderByDescending(b=>b.n).First().C;
        bool light=dominant.Lum>.34;
        var background=dominant.Mix(light?White:Black,light?.76:.68);
        var foreground=Ratio(background,White)>=Ratio(background,Black)?White:Black;
        // A colorful cluster is preferred over an isolated pixel; contrast is
        // guaranteed on the preview and the solid accent surface.
        var accent=bins.OrderByDescending(b=>b.n*(.30+b.C.Saturation)).First().C;
        for(int i=1;i<=20&&Ratio(background,accent)<4.5;i++)accent=accent.Mix(foreground,.15);
        if(Ratio(background,accent)<4.5)accent=foreground;
        return new(background.Hex,foreground.Hex,accent.Hex,light?"light":"dark");
    }
}
