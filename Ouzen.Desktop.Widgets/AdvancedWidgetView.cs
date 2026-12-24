using Microsoft.UI.Xaml.Automation;
using System.Net.Http;
using Path=System.IO.Path;

namespace Ouzen;
internal sealed partial class MainWindow
{
    void TuneAdvancedWidget(Obj v,string type)
    {
        if(!AdvancedWidgetLogic.Types.Contains(type))return;
        (int w,int h)=type switch{"weeklyweather"=>(340,350),"appointments"=>(360,238),"worldcities"=>(340,234),"powerdetail"=>(270,158),_=>(300,238)};
        v["width"]=w;v["height"]=h;v["size"]=17;v["title"]=true;v["refresh"]=type=="worldcities"?15:30;
        if(type=="appointments")v["appointments"]="";
        if(type=="worldcities")v["cityZones"]="";
    }
    async Task<bool> FetchWeeklyWeather(Obj draft)
    {
        var p=Stack();
        p.Children.Add(Hint(L("Optional · only the latitude/longitude you enter are sent to Open-Meteo when you press Fetch. Seven days are estimates, cached with their UTC fetch time. No location discovery or background request.","اختياري · لا يُرسل إلى Open-Meteo سوى خط العرض والطول اللذين تدخلهما عند الضغط على جلب. توقعات سبعة أيام تقديرية، تُحفظ مع وقت جلبها بالتوقيت العالمي. لا تحديد تلقائي للموقع أو اتصال في الخلفية.")));
        var lat=Field(p,L("Latitude","خط العرض"),draft.S("lat"));var lon=Field(p,L("Longitude","خط الطول"),draft.S("lon"));
        if(!await Dialog(L("Seven-day weather","طقس سبعة أيام"),p,L("Fetch forecast","جلب التوقعات")))return false;
        double Parse(string value,int bound){
            if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||!double.IsFinite(n)||Math.Abs(n)>bound)
                throw new InvalidDataException(L("Invalid coordinates","إحداثيات غير صالحة"));return n;
        }
        var a=Parse(lat.Text,90);var b=Parse(lon.Text,180);
        using var client=new HttpClient{Timeout=TimeSpan.FromSeconds(15)};
        var request=FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={a}&longitude={b}&daily=temperature_2m_min,temperature_2m_max&forecast_days=7&timezone=auto&temperature_unit=celsius");
        using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var reply=await client.GetAsync(request,HttpCompletionOption.ResponseHeadersRead,cts.Token);
        reply.EnsureSuccessStatusCode();
        if(reply.Content.Headers.ContentLength is >65536)throw new InvalidDataException(L("Forecast response too large","استجابة الطقس كبيرة"));
        using var input=await reply.Content.ReadAsStreamAsync(cts.Token);using var buffer=new MemoryStream();
        byte[] chunk=new byte[4096];int n;
        while((n=await input.ReadAsync(chunk.AsMemory(),cts.Token))>0){if(buffer.Length+n>65536)throw new InvalidDataException(L("Forecast response too large","استجابة الطقس كبيرة"));buffer.Write(chunk,0,n);}
        var doc=Node.Parse(buffer.ToArray(),documentOptions:new JsonDocumentOptions{MaxDepth=16}) as Obj??throw new InvalidDataException(L("Forecast unavailable","التوقعات غير متاحة"));
        var data=AdvancedWidgetLogic.Forecast(doc,DateTimeOffset.UtcNow);
        // Commit only after the complete, validated response. Failure retains
        // the prior explicitly stamped cached reading; no fabricated values.
        draft["weeklyLines"]=data.lines;draft["weeklyFetched"]=data.fetchedDate;
        draft["lat"]=a.ToString(CultureInfo.InvariantCulture);draft["lon"]=b.ToString(CultureInfo.InvariantCulture);return true;
    }
    async Task<bool> ConfigureCities(Obj draft)
    {
        var zones=TimeZoneInfo.GetSystemTimeZones().ToArray();
        var allowed=zones.Select(z=>z.Id).ToArray();
        var ids=AdvancedWidgetLogic.Lines(draft.S("cityZones"),6).Where(allowed.Contains).ToList();
        var p=Stack(9);
        p.Children.Add(Hint(L("Select up to six Windows time zones. Daylight saving is calculated by Windows; no internet.","اختر حتى ست مناطق زمنية من ويندوز. التوقيت الصيفي يحسبه النظام دون إنترنت.")));
        var select=Select(p,L("City / time zone","المدينة / المنطقة الزمنية"),zones.Select(z=>z.DisplayName).ToArray(),Math.Max(0,Array.FindIndex(zones,z=>z.Id==TimeZoneInfo.Local.Id)));
        AutomationProperties.SetAutomationId(select,"Ouzen.Widget.Cities.Zone");
        var entries=Stack(4);p.Children.Add(entries);
        void Fill(){
            entries.Children.Clear();
            foreach(var id in ids.ToArray()){
                var text=zones.First(z=>z.Id==id).DisplayName;
                entries.Children.Add(Pair(Txt(text,12,true,null,true),IconBtn("\uE711",L("Remove","إزالة"),()=>{ids.Remove(id);Fill();})));
            }
        }
        var add=Act(L("Add time zone","إضافة منطقة زمنية"),()=>{
            if(select.SelectedIndex>=0&&ids.Count<6&&!ids.Contains(zones[select.SelectedIndex].Id)){ids.Add(zones[select.SelectedIndex].Id);Fill();}
        },true,"\uE710");AutomationProperties.SetAutomationId(add,"Ouzen.Widget.Cities.Add");p.Children.Add(add);Fill();
        if(!await Dialog(L("World clocks","ساعات العالم"),p,L("Apply","تطبيق")))return false;
        draft["cityZones"]=AdvancedWidgetLogic.Cities(ids,allowed);
        return true;
    }
    void AdvancedWidgetContent(StackPanel panel,Obj draft,string type,Func<Task> apply)
    {
        if(type=="weeklyweather"){
            panel.Children.Add(Hint(L("Saved forecast · Open-Meteo. Readings are not live; the timestamp is shown even offline.","توقعات محفوظة · Open-Meteo. لا تُعدّ قراءة مباشرة، ويظهر وقت الجلب حتى دون إنترنت.")));
            panel.Children.Add(Txt(draft.S("weeklyFetched",L("No saved forecast","لا توجد توقعات محفوظة")),12,false,muted,true));
            var fetch=Btn(L("Fetch seven-day forecast","جلب توقعات سبعة أيام"),async()=>{if(await FetchWeeklyWeather(draft))await apply();},true);
            AutomationProperties.SetAutomationId(fetch,"Ouzen.Widget.Weekly.Fetch");panel.Children.Add(fetch);
        }else if(type=="appointments"){
            panel.Children.Add(Hint(L("Local calendar, no cloud sync. Use one appointment per line: YYYY-MM-DD HH:mm | title. Upcoming entries appear automatically. Maximum 12.","تقويم محلي دون مزامنة سحابية. اكتب كل موعد في سطر: YYYY-MM-DD HH:mm | العنوان. تظهر المواعيد القادمة تلقائيًا. الحد ١٢.")));
            var field=Field(panel,L("Appointments","المواعيد"),draft.S("appointments"),true);field.MaxLength=4096;
            AutomationProperties.SetAutomationId(field,"Ouzen.Widget.Appointments.Items");field.TextChanged+=(_,_)=>draft["appointments"]=field.Text;
        }else if(type=="worldcities"){
            panel.Children.Add(Hint(L("Times are calculated from Windows time zones, not fixed offsets.","تُحسب الساعات من المناطق الزمنية لويندوز، وليس من فرق ثابت.")));
            panel.Children.Add(Txt(string.Join("\n",AdvancedWidgetLogic.Lines(draft.S("cityZones"),6)),12,false,muted,true));
            var choose=Btn(L("Choose cities","اختيار المدن"),async()=>{if(await ConfigureCities(draft))await apply();},true);
            AutomationProperties.SetAutomationId(choose,"Ouzen.Widget.Cities.Configure");panel.Children.Add(choose);
        }else if(type=="launchergroup"){
            panel.Children.Add(Hint(L("Choose up to eight local shortcuts or applications. Click a row on the desktop to open that exact target; no commands or arguments are imported.","اختر حتى ثمانية اختصارات أو تطبيقات محلية. انقر على صف على سطح المكتب لفتح الهدف نفسه؛ لا استيراد للأوامر أو المعاملات.")));
            foreach(var value in draft.A("items").Select(x=>x?.ToString()??"").Take(8).ToArray()){
                var label=Txt(Path.GetFileNameWithoutExtension(value),12,true,null,true);
                Tip(label,value);
                var row=Pair(label,IconBtn("\uE711",L("Remove","إزالة"),()=>Run(async()=>{var arr=draft.A("items");var found=arr.FirstOrDefault(x=>x?.ToString()==value);if(found!=null)arr.Remove(found);await apply();})));
                panel.Children.Add(row);
            }
            var pick=Btn(L("Choose local shortcuts","اختيار اختصارات محلية"),async()=>{
                var picked=await Pick(true,".exe",".lnk");if(picked.Count==0)return;
                bool changed=false;
                foreach(var file in picked){
                    var path=Path.GetFullPath(file.Path);var ext=Path.GetExtension(path);
                    if(!Path.IsPathFullyQualified(path)||path.Length<4||path[1]!=':'||path[2]!='\\'||path.IndexOf(':',2)>=0||!new[]{".exe",".lnk"}.Contains(ext,StringComparer.OrdinalIgnoreCase))continue;
                    var arr=draft.A("items");if(arr.Count<8&&!arr.Any(x=>string.Equals(x?.ToString(),path,StringComparison.OrdinalIgnoreCase))){arr.Add(path);changed=true;}
                }
                if(changed)await apply();
            },true);
            AutomationProperties.SetAutomationId(pick,"Ouzen.Widget.Launchers.Choose");panel.Children.Add(pick);
        }else if(type=="powerdetail")
            panel.Children.Add(Hint(L("Battery charge/discharge power is the operating-system reported battery rate, not mains or whole-PC consumption. Remaining time is an OS estimate. Missing sensors display —.","معدل شحن أو تفريغ البطارية وفق قراءة نظام التشغيل، وليس استهلاك الكهرباء أو الجهاز كله. الوقت المتبقي تقديري من النظام. عند غياب المستشعر تظهر —.")));
    }
    string[] PackTypes()=>Widgets.Concat(LiveDesigns).Select(x=>x.id).Append("composition").Distinct(StringComparer.Ordinal).ToArray();
    void WidgetPackActions(StackPanel owner)
    {
        var export=Btn(L("Export design pack","تصدير حزمة تصاميم"),async()=>{
            var types=PackTypes();var widgets=S.A("widgets").OfType<Obj>().ToArray();
            var pack=AdvancedWidgetLogic.ExportPack(widgets,types);int count=pack.A("widgets").Count;
            if(count==0){Warn(L("No shareable widget designs","لا توجد تصاميم قابلة للمشاركة"));return;}
            int skipped=widgets.Length-count;
            if(!await Confirm(L($"Export {count} appearance-only widgets? {skipped} other widgets are omitted (private content or 32-design limit). Paths, locations and private labels are not included.",$"تصدير {count} تصميمًا فقط؟ سيُستبعد {skipped} ويدجت أخرى (محتوى خاص أو حد ٣٢ تصميمًا). لا تتضمن الحزمة المسارات أو المواقع أو الأسماء الخاصة.")))return;
            var file=await SaveAs("Ouzen-widget-pack",".ouzenwidgets");if(file==null)return;
            await FileIO.WriteTextAsync(file,pack.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));
        },false,"\uE898");
        var import=Btn(L("Import design pack","استيراد حزمة تصاميم"),async()=>{
            var file=(await Pick(false,".ouzenwidgets")).FirstOrDefault();if(file==null)return;
            var prop=await file.GetBasicPropertiesAsync();if(prop.Size>AdvancedWidgetLogic.MaxPackBytes)throw new InvalidDataException(L("Pack too large","الحزمة كبيرة"));
            string text;
            // Check again on the open stream and bound the read to the schema cap.
            using(var source=File.OpenRead(file.Path)){
                if(source.Length>AdvancedWidgetLogic.MaxPackBytes)throw new InvalidDataException(L("Pack too large","الحزمة كبيرة"));
                var bytes=new byte[AdvancedWidgetLogic.MaxPackBytes+1];int total=0,n;
                while(total<bytes.Length&&(n=await source.ReadAsync(bytes.AsMemory(total)))>0)total+=n;
                if(total>AdvancedWidgetLogic.MaxPackBytes)throw new InvalidDataException(L("Pack too large","الحزمة كبيرة"));
                text=new UTF8Encoding(false,true).GetString(bytes,0,total).TrimStart('\uFEFF');
            }
            var rows=AdvancedWidgetLogic.ParsePack(text,PackTypes());
            string names=string.Join("، ",rows.Select(v=>WidgetDesignName(v.S("type"))));
            if(!await Confirm(L($"Add {rows.Length} new widgets? Existing widgets remain unchanged.\n{names}",$"إضافة {rows.Length} ويدجت جديدة؟ تبقى الويدجت الموجودة دون تغيير.\n{names}")))return;
            var current=S.A("widgets").Count;if(current+rows.Length>128)throw new InvalidDataException(L("Too many widgets","عدد الويدجت كبير"));
            await Mutate(arr=>{
                foreach(var value in rows){var v=value.Copy();v["id"]=Access.Id();v["name"]=WidgetDesignName(v.S("type"));v["enabled"]=true;v["items"]=new Arr();arr.Add(v);}
            });
        },false,"\uE8E5");
        AutomationProperties.SetAutomationId(export,"Ouzen.Widget.Pack.Export");AutomationProperties.SetAutomationId(import,"Ouzen.Widget.Pack.Import");
        owner.Children.Add(Strip(export,import));
    }
}
