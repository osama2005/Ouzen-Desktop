global using Obj = System.Text.Json.Nodes.JsonObject;
global using Arr = System.Text.Json.Nodes.JsonArray;
global using Node = System.Text.Json.Nodes.JsonNode;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ouzen;

internal static class Access
{
    public static string S(this Obj? s, string key, string fallback = "") => s?[key]?.ToString() ?? fallback;
    public static int I(this Obj? s, string key, int fallback = 0) => int.TryParse(s.S(key), out int n) ? n : fallback;
    public static bool B(this Obj? s, string key, bool fallback = false) => bool.TryParse(s.S(key), out bool b) ? b : fallback;
    public static Arr A(this Obj s, string key)
    {
        if (s[key] is not Arr)
            s[key] = new Arr();
        return s[key]!.AsArray();
    }
    public static Obj O(this Obj s, string key) => s[key] as Obj ?? new Obj();
    public static Obj Copy(this Obj s) => s.DeepClone().AsObject();
    public static string Id() => Guid.NewGuid().ToString("N");
}
internal sealed partial class DeskModel : ObservableObject
{
    [ObservableProperty] public partial string Page { get; set; } = "home";
    [ObservableProperty] public partial string Query { get; set; } = "";
    [ObservableProperty] public partial string Active { get; set; } = "desktop";
    [ObservableProperty]
    public partial bool Safe
    {
        get; set;
    }
    [ObservableProperty] public partial string Warning { get; set; } = "";
    public Obj State { get; private set; } = new();
    public Arr Displays { get; private set; } = new();
    public Obj Organizer { get; private set; } = new();
    public int Revision { get; private set; } = -1;
    public bool Arabic => State.S("lang", System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == "ar";
    public string L(string en, string ar) => Arabic ? ar : en;
    Library? db;
    public Library Db => db ??= new Library();
    public void DisposeLibrary() => db?.Dispose();
    public List<Wall> Walls => Db.All();
    public string Filter = "all", Sort = "recent";
    public bool ListMode;
    public Wall? Selected;
    public event Action? Redraw;
    public IEnumerable<Wall> Filtered(IEnumerable<Wall>? source = null)
    {
        var seq = (source ?? Walls).Where(w => (w.Type == "image" || w.Type == "video") && (Filter == "all" || Filter == w.Type || Filter == "favorites" && w.Star) && (w.Name + " " + w.Category + " " + w.Type).Contains(Query, StringComparison.CurrentCultureIgnoreCase));
        return Sort switch
        {
            "az" => seq.OrderBy(w => w.Name),
            "za" => seq.OrderByDescending(w => w.Name),
            "type" => seq.OrderBy(w => w.Type),
            _ => seq
        };
    }
    [RelayCommand]
    public void Navigate(string name)
    {
        if (Page == name && Query.Length == 0)
            return;
        Page = name;
        Query = "";
        Redraw?.Invoke();
    }
    public void Accept(Obj reply)
    {
        State = reply.O("state");
        Revision = reply.I("revision");
        Displays = reply.A("displays");
        Organizer = reply.O("organizer");
        Active = reply.S("active", "desktop");
        Safe = reply.B("safe");
        Warning = reply.S("warning");
    }
    public async Task Read(bool launch = false) => Accept(await Pipe.Ask(new() { { "cmd", "get" } }, launch));
    public async Task Change(string cmd = "save", Obj? data = null, bool value = false,bool applyWallpaper=false)
    {
        var m = new Obj { { "cmd", cmd }, { "revision", Revision }, { "value", value } };
        if (cmd == "save"){
            m["state"] = (data ?? State).DeepClone();
            if(applyWallpaper)m["applyWallpaper"]=true;
        }
        try
        {
            Accept(await Pipe.Ask(m));
        }
        catch { try { await Read(); } catch { } throw; }
    }
}
