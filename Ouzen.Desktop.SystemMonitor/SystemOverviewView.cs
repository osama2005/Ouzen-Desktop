namespace Ouzen;

internal sealed partial class MainWindow
{
    void LocalSystemOverview()
    {
        var section=Section(L("Local system overview","نظرة عامة محلية للنظام"),
            L("Live readings from Windows only. Network totals are for active physical network interfaces (LAN included), not Internet-only data, and are not a billing meter. A dash means unavailable.","قراءات حيّة من ويندوز فقط. إجمالي الشبكة للواجهات المادية النشطة (يشمل الشبكة المحلية)، وليس استهلاك الإنترنت وحده ولا مقياس فوترة. الشرطة تعني قراءة غير متوفّرة."));
        var power=Stack(5);power.Children.Add(Txt(L("Battery & power","البطارية والطاقة"),16,true));
        power.Children.Add(Live("overview.power",15,true));
        var net=Stack(5);net.Children.Add(Txt(L("Network traffic","حركة بيانات الشبكة"),16,true));
        net.Children.Add(Live("overview.net",15,true));
        var disk=Stack(5);disk.Children.Add(Txt(L("Disk space & activity","مساحة القرص ونشاطه"),16,true));
        disk.Children.Add(Live("overview.disk",15,true));
        section.Children.Add(Across(new[]{Box(power,10),Box(net,10),Box(disk,10)},WidthAvailable>700?3:1,9));
        liveDraw.Add(m=>
        {
            void Set(string id,string value){if(liveCards.TryGetValue(id,out var text))text.Text=value;}
            string Source(string key)=>m[key]==null?"":m.S(key);
            string Percent(int value)=>value is >=0 and <=100?value.ToString(CultureInfo.CurrentCulture)+"%":"—";
            string Gig(string key)=>ulong.TryParse(Source(key),NumberStyles.Integer,CultureInfo.InvariantCulture,out var bytes)?$"{bytes/1073741824d:N2} GiB":"—";
            int presence=m.I("batteryPresence",-1),percent=m.I("battery",-1),seconds=m.I("seconds",-1),supply=m.I("powerSource",-1);
            string powerSource=supply==1?L("AC power","الشاحن موصول"):supply==0?L("Battery power","طاقة البطارية"):"—";
            string battery=presence==0?L("No battery detected","لم تُرصد بطارية"):Percent(percent);
            if(presence!=0&&seconds>=0)battery+=" · "+TimeSpan.FromSeconds(seconds).ToString(@"d\.hh\:mm");
            Set("overview.power",battery+"\n"+powerSource+(m.B("charging")?L(" · Charging"," · جارٍ الشحن"):""));
            Set("overview.net",(Source("adapter").Length==0?"—":Source("adapter"))+"\n↓ "+Rate(m,"down")+"  ↑ "+Rate(m,"up")+"\n"+
                L("Received ","الاستلام ")+Gig("rx")+" · "+L("Sent ","الإرسال ")+Gig("tx"));
            var drives=m["drives"] as Arr;
            var valid=drives?.OfType<Obj>().Where(d=>double.TryParse(d.S("size"),NumberStyles.Float,CultureInfo.InvariantCulture,out var size)&&
                double.IsFinite(size)&&size>0&&double.TryParse(d.S("free"),NumberStyles.Float,CultureInfo.InvariantCulture,out var free)&&double.IsFinite(free)&&free>=0&&free<=size)
                .Select(d=>d.S("drive")+" "+d.S("free")+" / "+d.S("size")+" GiB").ToArray()??[];
            Set("overview.disk",(valid.Length==0?"—":string.Join("\n",valid))+"\nR "+Rate(m,"read")+" · W "+Rate(m,"write"));
        });
    }
}
