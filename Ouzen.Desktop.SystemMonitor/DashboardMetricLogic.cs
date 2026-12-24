using System.Globalization;
using System.Text.Json.Nodes;
namespace Ouzen;

// Home uses only reported Windows readings. Invalid or absent readings stay
// unavailable instead of becoming zero, and the system volume is preferred.
internal static class DashboardMetricLogic
{
    internal readonly record struct Capacity(string Name,double Used,double Total)
    {
        internal double Percent => 100*Used/Total;
    }

    internal static double? Number(JsonObject? item,string key)
    {
        if(double.TryParse(item?[key]?.ToString(),NumberStyles.Float,CultureInfo.InvariantCulture,out var value)
            && double.IsFinite(value))return value;
        return null;
    }

    internal static double? Percent(JsonObject? item,string key)
    {
        var n=Number(item,key);
        return n is >=0 and <=100 ? n : null;
    }

    static Capacity? Valid(string name,double? used,double? total)
    {
        if(used is double u && total is double t && t>0 && u>=0 && u<=t)
            return new Capacity(name,u,t);
        return null;
    }

    internal static Capacity? Memory(JsonObject? item)=>Valid("",Number(item,"used"),Number(item,"total"));

    internal static Capacity? Storage(JsonObject? item,string preferred)
    {
        if(item?["drives"] is not JsonArray drives)return null;
        var valid=new List<Capacity>();
        foreach(var drive in drives.OfType<JsonObject>())
        {
            var name=drive["drive"]?.ToString()??"";
            var size=Number(drive,"size");var free=Number(drive,"free");
            if(name.Length==0 || size is not double total || free is not double available || available<0 || available>total)continue;
            if(Valid(name,total-available,size) is Capacity capacity)valid.Add(capacity);
        }
        if(valid.Count==0)return null;
        int match=valid.FindIndex(x=>string.Equals(x.Name.TrimEnd('\\','/'),preferred.TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase));
        return valid[match<0?0:match];
    }

    internal static double?[] Recent(IEnumerable<JsonObject> readings,string key,int limit=24)=>
        readings.TakeLast(Math.Clamp(limit,2,90)).Select(m=>Percent(m,key)).ToArray();
}
