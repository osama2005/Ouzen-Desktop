using System.Text.Json.Nodes;
using Ouzen;

int n=0;
void Expect(bool truth,string name)
{
    if(!truth)throw new InvalidDataException(name);
    n++;Console.WriteLine("PASS "+name);
}
var o=new JsonObject{["id"]="existing",["x"]=123,["widgetTheme"]="dark",["studioWeather"]="unknown reading"};
Expect(StudioLogic.Parts(o).Length==0,"missing parts empty");
o["studioParts"]="weather,clock,unknown,weather,media";
Expect(StudioLogic.Parts(o).SequenceEqual(new[]{"weather","clock","media"}),"ordered allowlist and no duplicates");
o["studioParts"]=new JsonArray("clock");
Expect(StudioLogic.Parts(o).Length==0,"reject non-scalar list");
o["studioParts"]=new string('a',65);
Expect(StudioLogic.Parts(o).Length==0,"bound string parsing");
Expect(StudioLogic.Encode(new[]{"battery","bogus","clock","battery"})=="battery,clock","canonical serialize");
Expect(StudioLogic.Weather("—")=="","unavailable weather not numeric");
Expect(StudioLogic.Weather("22 °C · test")=="","missing attribution not accepted");
const string sample="22 °C   ·   12/1/2026 8:12\nOpen-Meteo"; // synthetic fixture only
Expect(StudioLogic.Weather(sample)==sample,"preserve complete timestamp and attribution");
StudioLogic.Set(o,"  اختباري ",new[]{"clock","weather","media"},true,sample);
Expect(o["name"]!.GetValue<string>()=="اختباري"&&StudioLogic.Grid(o),"valid name and grid");
Expect(o["id"]!.GetValue<string>()=="existing"&&o["x"]!.GetValue<int>()==123&&o["widgetTheme"]!.GetValue<string>()=="dark","preserve unrelated identity and placement");
Expect(o["studioWeather"]!.GetValue<string>()==sample,"actual selected snapshot copied without changes");
Expect(o.All(p=>p.Value is JsonValue),"scalar-only settings compatible with backup");
var restored=JsonNode.Parse(o.ToJsonString())!.AsObject();
Expect(StudioLogic.Parts(restored).SequenceEqual(new[]{"clock","weather","media"})&&StudioLogic.Grid(restored),"JSON order and layout survive restart");
StudioLogic.Set(restored,"Widget",new[]{"battery","media"},false,sample);
Expect(!restored.ContainsKey("studioWeather")&&!StudioLogic.Grid(restored),"unused snapshot removed");
var before=restored.ToJsonString();
try{StudioLogic.Set(restored,"",new[]{"battery"},true,"");throw new Exception("invalid name accepted");}
catch(InvalidDataException){}
Expect(restored.ToJsonString()==before,"invalid input leaves state unchanged");
try{StudioLogic.Set(restored,"Valid",["unrecognized"],true,"");throw new Exception("invalid parts accepted");}
catch(InvalidDataException){}
Expect(restored.ToJsonString()==before,"empty selection leaves state unchanged");
Console.WriteLine($"{n} composition logic checks");
