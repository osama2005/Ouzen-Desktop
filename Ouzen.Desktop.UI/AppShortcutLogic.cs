using System.Text.Json.Nodes;
namespace Ouzen;

internal static class AppShortcutLogic
{
    internal const string Key="appShortcuts";
    internal static readonly (string Id,string Default,string En,string Ar)[] Actions=[
        ("search","Ctrl+F","Search current library","بحث المكتبة الحالية"),
        ("quick","Ctrl+K","Quick search","البحث السريع"),
        ("next","Ctrl+Tab","Next page","الصفحة التالية"),
        ("previous","Ctrl+Shift+Tab","Previous page","الصفحة السابقة"),
        ("back","Alt+Left","Back","رجوع"),
        ("refresh","F5","Refresh","تحديث"),
        ("open","Ctrl+O","Open or import file","فتح أو استيراد ملف"),
        ("settings.general","","General settings","الإعدادات العامة"),
        ("settings.appearance","","Appearance settings","إعدادات المظهر"),
        ("settings.performance","","Performance settings","إعدادات الأداء"),
        ("settings.displays","","Display settings","إعدادات الشاشات"),
        ("settings.storage","","Storage settings","إعدادات التخزين"),
        ("settings.updates","","Update settings","إعدادات التحديث"),
        ("settings.advanced","","Advanced settings","الإعدادات المتقدمة"),
        ("settings.shortcuts","","Shortcut settings","إعدادات الاختصارات"),
        ("settings.accessibility","","Accessibility settings","تسهيل الاستخدام"),
        ("settings.notifications","","Notification center","مركز الإشعارات"),
        ("settings.changelog","","What’s new","ما الجديد")
    ];
    internal static readonly string[] Chords=["","Ctrl+F","Ctrl+K","Ctrl+Tab","Ctrl+Shift+Tab","Alt+Left","F5","Ctrl+O",
        "Ctrl+Shift+G","Ctrl+Shift+P","Ctrl+Shift+M","Ctrl+Shift+D","Ctrl+Shift+B","Ctrl+Shift+U","Ctrl+Shift+I","Ctrl+Shift+K",
        "Ctrl+Shift+F","Ctrl+Shift+O","Ctrl+Shift+R","Ctrl+Shift+S","Ctrl+Shift+W","Ctrl+Shift+L","Ctrl+Shift+A","Ctrl+Shift+N","Ctrl+Shift+T","Ctrl+Shift+Y","Ctrl+Shift+J"];
    internal static Dictionary<string,string> Defaults()=>Actions.ToDictionary(x=>x.Id,x=>x.Default,StringComparer.Ordinal);
    internal static bool Validate(IReadOnlyDictionary<string,string> map,out string conflict)
    {
        conflict="";
        if(map.Count!=Actions.Length||map.Keys.Any(k=>!Actions.Any(a=>a.Id==k))||map.Values.Any(v=>!Chords.Contains(v,StringComparer.Ordinal)))
        {conflict="invalid";return false;}
        var duplicate=map.Where(x=>x.Value.Length>0).GroupBy(x=>x.Value,StringComparer.Ordinal).FirstOrDefault(g=>g.Count()>1);
        if(duplicate!=null){conflict=duplicate.Key;return false;}
        return true;
    }
    internal static Dictionary<string,string> Load(JsonObject state,out bool rejected)
    {
        var map=Defaults();rejected=false;
        if(state[Key]==null)return map;
        if(state[Key] is not JsonObject saved){rejected=true;return map;}
        foreach(var pair in saved)
        {
            if(!map.ContainsKey(pair.Key)||pair.Value is not JsonValue v||!v.TryGetValue<string>(out var chord)||chord==null)
            {rejected=true;return Defaults();}
            map[pair.Key]=chord;
        }
        if(!Validate(map,out _)){rejected=true;return Defaults();}
        return map;
    }
    internal static JsonObject Store(IReadOnlyDictionary<string,string> map)
    {
        if(!Validate(map,out var conflict))throw new InvalidDataException(conflict);
        var o=new JsonObject();
        foreach(var pair in map)o[pair.Key]=pair.Value;
        return o;
    }
}
