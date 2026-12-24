namespace Ouzen;

// Fixed, bilingual searchable settings catalog. No shell commands or paths
// come from a search query, and matches only select known local sections.
internal static class QualitySettingsLogic
{
    internal sealed record Setting(string Tab,string English,string Arabic,string Words = "");
    internal static readonly Setting[] Entries = [
        new("general","Language","اللغة","Arabic English عربي إنجليزي RTL LTR"),
        new("general","Start with Windows","تشغيل مع ويندوز","startup login boot بدء التشغيل"),
        new("general","Background and tray","الخلفية وجوار الساعة","close minimize exit تصغير إغلاق خروج"),
        new("general","First-run setup","معالج الإعداد الأول","onboarding welcome wizard أول تشغيل"),
        new("appearance","Theme and colors","الثيم والألوان","dark light palette accent ليموني داكن فاتح لون"),
        new("appearance","Glass and background","الزجاجية والخلفية","glass transparency tint blur شفافية زجاج"),
        new("appearance","Typography and text size","الخطوط وحجم النص","font size scale خط تكبير"),
        new("appearance","Top menu and layout","القائمة العلوية والتخطيط","icons radius spacing corners كثافة مسافات زوايا"),
        new("appearance","Saved appearance presets","المظاهر المحفوظة","preview save revert undo معاينة ثيم تراجع"),
        new("performance","Performance mode and frame rate","وضع الأداء ومعدل الإطارات","fps acceleration cpu ram resources معالج ذاكرة"),
        new("performance","Battery and full-screen video","البطارية والفيديو بملء الشاشة","battery saver pause games توفير الطاقة إيقاف"),
        new("performance","Widget update performance","أداء تحديث الويدجت","hidden cadence refresh periodic ويدجت مخفية معدل"),
        new("displays","Display arrangement and DPI","ترتيب الشاشات ودقتها","screen monitors resolution كشف شاشات"),
        new("storage","Thumbnail cache","ذاكرة معاينات الصور","cache thumbnail rebuild صور مصغرة"),
        new("storage","Settings backup and restore","نسخ الإعدادات واستعادتها","export import backup json تصدير استيراد نسخ احتياطي"),
        new("storage","Monitor history","سجل المراقبة","history erase سجل الأداء"),
        new("updates","Automatic GitHub update checks","التحقق التلقائي من تحديثات GitHub","update download installer release check تحديث ترقية"),
        new("updates","Offline release verification","التحقق من الإصدار محليًا","manifest verify توقيع ملف"),
        new("accessibility","Text scale and contrast","تكبير الخط والتباين","accessible high contrast reading حجم قراءة تباين"),
        new("accessibility","Page and widget animations","حركة الصفحات والويدجت","motion animation reduce effects انتقالات سلاسة"),
        new("accessibility","Dock motion","حركة شريط التطبيقات","dock animation reduce شريط"),
        new("accessibility","Interface sounds","أصوات الواجهة","sound audio mute مؤثرات صوت كتم"),
        new("shortcuts","Keyboard shortcuts","اختصارات لوحة المفاتيح","hotkeys key combination كيبورد مفاتيح تعيين"),
        new("notifications","Notification center","مركز الإشعارات","event alert updates warning status تنبيه أحداث تحديث"),
        new("advanced","Safe mode and troubleshooting","الوضع الآمن وحل المشاكل","safe startup recovery crash diagnostic أمان تشخيص مشكلة"),
        new("advanced","Restore Windows settings","استعادة إعدادات ويندوز","revert reload reset engine استعادة إعادة ضبط"),
        new("changelog","What's new","ما الجديد","release changes changelog version سجل تغييرات إصدار جديد")
    ];
    internal static IReadOnlyList<Setting> Search(string query,bool ar)
    {
        string q=QuickSearchLogic.Normalize(query[..Math.Min(query.Length,128)]);
        if(q.Length==0)return [];
        var tokens=q.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        return Entries.Select(e=>{
            var name=QuickSearchLogic.Normalize(ar?e.Arabic:e.English);
            var alternate=QuickSearchLogic.Normalize(ar?e.English:e.Arabic);
            var words=QuickSearchLogic.Normalize(e.Words);
            var hay=name+" "+alternate+" "+words;
            int rank=tokens.All(t=>hay.Contains(t,StringComparison.Ordinal))?
                (name==q||alternate==q?100:name.StartsWith(q,StringComparison.Ordinal)?80:name.Contains(q,StringComparison.Ordinal)?60:30):-1;
            return (Entry:e,Rank:rank);
        }).Where(x=>x.Rank>=0).OrderByDescending(x=>x.Rank).Select(x=>x.Entry).ToArray();
    }
}
internal sealed class QualityEventLog
{
    internal sealed record Entry(long Id,DateTimeOffset Time,string Kind,string Text);
    const int Capacity=50;
    readonly List<Entry> entries=[];
    long nextId,readThrough;
    internal IReadOnlyList<Entry> Entries=>entries.AsReadOnly();
    internal int Unread=>entries.Count(e=>e.Id>readThrough);
    internal void Add(string kind,string message,DateTimeOffset now)
    {
        if(string.IsNullOrWhiteSpace(message))return;
        // Session only: never write exception paths or personal local file names to disk.
        message=message[..Math.Min(512,message.Length)];
        if(entries.Count>0&&entries[0].Kind==kind&&entries[0].Text==message&&
           now-entries[0].Time<TimeSpan.FromSeconds(30))return;
        entries.Insert(0,new Entry(++nextId,now,kind,message));
        if(entries.Count>Capacity)entries.RemoveAt(entries.Count-1);
    }
    internal void MarkRead()=>readThrough=nextId;
    internal void Clear(){entries.Clear();MarkRead();}
}
