using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Ouzen;
internal static class AdvancedWidgetLogic
{
    internal static readonly string[] Types = ["weeklyweather","appointments","worldcities","powerdetail","launchergroup"];
    internal const int MaxPackBytes=256*1024;
    internal static string[] Lines(string? input,int max) =>
        (input??"").Replace("\r","").Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Take(max).ToArray();
    internal static string Appointments(string input)
    {
        if(input.Length>4096||Lines(input,13).Length>12)throw new InvalidDataException("Maximum 12 appointments / ١٢ موعدًا كحد أقصى");
        var rows=new List<(DateTime date,string title)>();
        foreach(var line in Lines(input,12)){
            var sep=line.IndexOf('|');
            if(sep<0||!DateTime.TryParseExact(line[..sep].Trim(),"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)
                ||date.Year<2000||date.Year>2099)throw new InvalidDataException("Use YYYY-MM-DD HH:mm | title / استخدم التاريخ والوقت ثم العنوان");
            string title=line[(sep+1)..].Trim();
            if(title.Length is <1 or >80||title.Any(char.IsControl)||title.Contains('|'))throw new InvalidDataException("Invalid appointment title / عنوان الموعد غير صالح");
            rows.Add((date,title));
        }
        return string.Join("\n",rows.OrderBy(x=>x.date).ThenBy(x=>x.title,StringComparer.Ordinal).Select(x=>x.date.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)+" | "+x.title));
    }
    internal static string Cities(IEnumerable<string> selected,IReadOnlyCollection<string> allowed)
    {
        var ids=selected.ToArray();
        if(ids.Length>6||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length||ids.Any(x=>x.Length>128||x.Any(char.IsControl)||!allowed.Contains(x)))
            throw new InvalidDataException("Invalid city selection / اختيار المدينة غير صالح");
        return string.Join("\n",ids);
    }
    internal static (string lines,string fetchedDate) Forecast(JsonObject data,DateTimeOffset fetched)
    {
        var days=data["daily"] as JsonObject??throw new InvalidDataException("Forecast missing / التوقعات غير متاحة");
        if(data["daily_units"]?["temperature_2m_min"]?.ToString()!="°C"||data["daily_units"]?["temperature_2m_max"]?.ToString()!="°C")
            throw new InvalidDataException("Unexpected temperature units / وحدات الحرارة غير متوقعة");
        var dates=days["time"] as JsonArray;var mins=days["temperature_2m_min"] as JsonArray;var maxs=days["temperature_2m_max"] as JsonArray;
        if(dates?.Count!=7||mins?.Count!=7||maxs?.Count!=7)throw new InvalidDataException("Incomplete forecast / توقعات غير مكتملة");
        var rows=new List<string>();DateTime? prev=null;
        for(int i=0;i<7;i++){
            if(!DateTime.TryParseExact(dates[i]?.ToString(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)
               ||(prev.HasValue&&date!=prev.Value.AddDays(1)))throw new InvalidDataException("Invalid forecast dates / تواريخ غير صالحة");
            prev=date;
            if(mins[i] is not JsonValue lo||maxs[i] is not JsonValue hi||!lo.TryGetValue<double>(out var low)||!hi.TryGetValue<double>(out var high)||
                !double.IsFinite(low)||!double.IsFinite(high)||low< -100||high>100||low>high)rows.Add(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"  —");
            else rows.Add(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"  "+Math.Round(low).ToString(CultureInfo.InvariantCulture)+" / "+Math.Round(high).ToString(CultureInfo.InvariantCulture)+" °C");
        }
        return (string.Join("\n",rows),fetched.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'",CultureInfo.InvariantCulture));
    }
    internal static bool Move(List<string> order,string from,string to)
    {
        int a=order.IndexOf(from),b=order.IndexOf(to);if(a<0||b<0||a==b)return false;
        order.RemoveAt(a);order.Insert(b,from);return true;
    }
    // Pure drag target resolution. Coordinates are measured in the same
    // editor-local space, and only the currently selected component rows can
    // be targets. Gaps, release outside the rows, and short clicks cancel.
    internal static string? DragTarget(string source,double startX,double startY,double x,double y,
        IEnumerable<(string id,double left,double top,double width,double height)> rows)
    {
        if(!double.IsFinite(x)||!double.IsFinite(y)||!double.IsFinite(startX)||!double.IsFinite(startY)||
            Math.Abs(x-startX)+Math.Abs(y-startY)<8)return null;
        var hits=rows.Where(r=>r.id!=source&&r.width>0&&r.height>0&&
            double.IsFinite(r.left)&&double.IsFinite(r.top)&&double.IsFinite(r.width)&&double.IsFinite(r.height)&&
            x>=r.left&&x<r.left+r.width&&y>=r.top&&y<r.top+r.height).Take(2).ToArray();
        return hits.Length==1?hits[0].id:null;
    }
    // Appearance-only packs. Never serialize local file references, contents,
    // locations, executable targets, credentials, custom profile rules or IDs.
    static readonly HashSet<string> Excluded=new(["launcher","launchergroup","photo","music","clipboard","notes","todo","agenda","appointments","text","actions","meeting","countdown","weather","forecast","weeklyweather","ref_weather_color","soft_weather_blob","soft_weather_tile","soft_weather_pill","arabic_prayer"],StringComparer.Ordinal);
    internal static bool PackType(string type,IReadOnlyCollection<string> allowed)=>allowed.Contains(type)&&!Excluded.Contains(type);
    static readonly Dictionary<string,(int lo,int hi)> Integers=new(StringComparer.Ordinal){
        ["x"]=(-20000,20000),["y"]=(-20000,20000),["width"]=(96,1600),["height"]=(52,1600),["radius"]=(0,90),["opacity"]=(12,100),["size"]=(9,136),["refresh"]=(1,60),["gridGap"]=(0,64),["pad"]=(0,50),["offset"]=(-720,840)
    };
    static readonly HashSet<string> Bools=new(["night","island","border","shadow","title","seconds","clock12","arabicDigits","autoGrid","gridMotion","adaptiveGlass"],StringComparer.Ordinal);
    static readonly Dictionary<string,string[]> Choices=new(StringComparer.Ordinal){
       ["style"]=["minimal","classic","modern","transparent","glass","compact","outline","solid"],["face"]=["studio","dots","live"],
       ["widgetTheme"]=["light","dark","system"],["controlStyle"]=["original","round","soft","outline"],["adaptiveWidget"]=["off","time","ac"],
       ["studioLayout"]=["grid","stack"]
    };
    static JsonObject Filter(JsonObject item,IReadOnlyCollection<string> allowed)
    {
        string type=item["type"]?.GetValue<string>()??"";
        if(!PackType(type,allowed))throw new InvalidDataException("Unsafe/unknown widget type / نوع غير مدعوم في الحزمة");
        var dest=new JsonObject{{"type",type}};
        foreach(var kv in Integers)if(item[kv.Key] is JsonValue v&&v.TryGetValue<int>(out var n)&&n>=kv.Value.lo&&n<=kv.Value.hi)dest[kv.Key]=n;
        foreach(var key in Bools)if(item[key] is JsonValue v&&v.TryGetValue<bool>(out var b))dest[key]=b;
        foreach(var kv in Choices)if(item[kv.Key] is JsonValue v&&v.TryGetValue<string>(out var x)&&kv.Value.Contains(x))dest[kv.Key]=x;
        foreach(var key in new[]{"fg","bg","accent"})if(item[key] is JsonValue v&&v.TryGetValue<string>(out var col)&&col.Length==7&&col[0]=='#'&&col[1..].All(Uri.IsHexDigit))dest[key]=col;
        if(type=="composition"){var parts=StudioLogic.Encode(StudioLogic.Parts(item));if(parts.Length==0)throw new InvalidDataException("Empty composition / تركيب فارغ");dest["studioParts"]=parts;}
        return dest;
    }
    internal static JsonObject ExportPack(IEnumerable<JsonObject> widgets,IReadOnlyCollection<string> allowed)
    {
        var arr=new JsonArray();
        foreach(var w in widgets.Where(x=>PackType(x["type"]?.ToString()??"",allowed)).Take(32))arr.Add(Filter(w,allowed));
        return new JsonObject{{"format","ouzen-widget-pack"},{"schema",1},{"widgets",arr}};
    }
    internal static JsonObject[] ParsePack(string text,IReadOnlyCollection<string> allowed)
    {
        if(Encoding.UTF8.GetByteCount(text)>MaxPackBytes)throw new InvalidDataException("Pack too large / الحزمة كبيرة");
        var doc=JsonNode.Parse(text,documentOptions:new System.Text.Json.JsonDocumentOptions{MaxDepth=12}) as JsonObject;
        if(doc==null||doc["format"]?.ToString()!="ouzen-widget-pack"||doc["schema"] is not JsonValue n||!n.TryGetValue<int>(out int version)||version!=1
            ||doc.Any(x=>x.Key is not ("format" or "schema" or "widgets"))||doc["widgets"] is not JsonArray a||a.Count is <1 or >32)
            throw new InvalidDataException("Invalid widget pack / حزمة غير صالحة");
        var output=new List<JsonObject>();
        foreach(var node in a){
            if(node is not JsonObject row)throw new InvalidDataException("Invalid widget entry / عنصر غير صالح");
            var filtered=Filter(row,allowed);
            // Reject instead of silently accepting hidden path/commands or invalid fields.
            if(!JsonNode.DeepEquals(row,filtered))throw new InvalidDataException("Unexpected or invalid pack field / حقل غير مسموح");
            output.Add(filtered);
        }
        return output.ToArray();
    }
}
