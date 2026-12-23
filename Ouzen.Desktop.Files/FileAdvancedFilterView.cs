using Ouzen.Files;
using System.Globalization;

namespace Ouzen;

internal sealed partial class MainWindow
{
    UIElement BuildAdvancedFileFilter(int index,FileTab current,TextBox nameFilter)
    {
        var form=Stack(7);
        var expander=new Expander{
            Header=L("Advanced filters","تصفية متقدمة")+(current.Advanced.Active?" •":""),
            IsExpanded=current.AdvancedOpen,Content=form,HorizontalAlignment=HorizontalAlignment.Stretch};
        expander.Expanding+=(_,_)=>current.AdvancedOpen=true;
        expander.Collapsed+=(_,_)=>current.AdvancedOpen=false;
        var types=new ComboBox{
            Header=L("Item type","نوع العنصر"),
            ItemsSource=Ar?new[]{"الكل","ملفات","مجلدات","صور","صوت","فيديو","مستندات","أرشيف","أخرى"}:
                new[]{"Any type","Files","Folders","Images","Audio","Video","Documents","Archives","Other"},
            SelectedIndex=(int)current.Advanced.Type,HorizontalAlignment=HorizontalAlignment.Stretch};
        var minimum=new TextBox{Header=L("Minimum size (MiB)","أدنى حجم (ميبيبايت)"),Text=current.MinMiB,
            PlaceholderText=L("Any","أي حجم"),FlowDirection=FlowDirection.LeftToRight};
        var maximum=new TextBox{Header=L("Maximum size (MiB)","أقصى حجم (ميبيبايت)"),Text=current.MaxMiB,
            PlaceholderText=L("Any","أي حجم"),FlowDirection=FlowDirection.LeftToRight};
        var period=new ComboBox{
            Header=L("Modified date","تاريخ التعديل"),
            ItemsSource=Ar?new[]{"أي تاريخ","آخر 24 ساعة","آخر 7 أيام","آخر 30 يومًا","آخر 365 يومًا","أقدم من 30 يومًا"}:
                new[]{"Any date","Last 24 hours","Last 7 days","Last 30 days","Last 365 days","Older than 30 days"},
            SelectedIndex=current.ModifiedPeriod,HorizontalAlignment=HorizontalAlignment.Stretch};
        var error=Hint("");
        FilePanes[index].SyncAdvancedControls=()=>{
            if(!ReferenceEquals(FilePanes[index].Current,current))return;
            types.SelectedIndex=(int)current.Advanced.Type;
            minimum.Text=current.MinMiB;maximum.Text=current.MaxMiB;
            period.SelectedIndex=current.ModifiedPeriod;
            expander.Header=L("Advanced filters","تصفية متقدمة")+(current.Advanced.Active?" •":"");
        };
        form.Children.Add(types);form.Children.Add(minimum);form.Children.Add(maximum);form.Children.Add(period);
        form.Children.Add(Hint(L("Size uses file bytes; folders without a known size are excluded from size ranges. Type is classified by extension. Date and name filters combine with the selected type.",
            "يُحسب الحجم من بايتات الملف، وتُستثنى المجلدات التي لا يُعرف حجمها عند تحديد نطاق الحجم. يُصنّف النوع بحسب الامتداد. تتحد تصفية التاريخ والاسم مع النوع المختار.")));
        form.Children.Add(error);
        void Apply()
        {
            if(!ReferenceEquals(FilePanes[index].Current,current))return;
            try{
                long? ConvertMiB(string value){
                    if(string.IsNullOrWhiteSpace(value))return null;
                    // Support both Western and Arabic input digits; use the same MiB unit.
                    value=string.Concat(value.Trim().Select(c=>char.GetNumericValue(c) is double n&&n>=0&&n<=9&&n==Math.Floor(n)?((int)n).ToString(CultureInfo.InvariantCulture):c=='٫'?".":c.ToString()));
                    if(!decimal.TryParse(value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out decimal v)||v<0||v>long.MaxValue/1048576m)
                        throw new ArgumentException(L("Enter a valid nonnegative size in MiB.","أدخل حجمًا صالحًا غير سالب بالميبيبايت."));
                    return (long)decimal.Floor(v*1048576);
                }
                var now=DateTime.UtcNow;
                DateTime? from=period.SelectedIndex switch{1=>now.AddDays(-1),2=>now.AddDays(-7),3=>now.AddDays(-30),4=>now.AddDays(-365),_=>null};
                DateTime? until=period.SelectedIndex==5?now.AddDays(-30):null;
                var f=new LocalFileManager.AdvancedFilter((LocalFileManager.ItemType)Math.Max(0,types.SelectedIndex),ConvertMiB(minimum.Text),ConvertMiB(maximum.Text),from,until);
                f.Validate();current.Advanced=f;current.MinMiB=minimum.Text;current.MaxMiB=maximum.Text;current.ModifiedPeriod=period.SelectedIndex;
                expander.Header=L("Advanced filters","تصفية متقدمة")+(f.Active?" •":"");error.Text="";
                // The local field and global toolbar share the R3 authoritative
                // query route, including empty queries and deferred echo dedupe.
                ApplyFileFilter(index,nameFilter.Text);
            }catch(Exception ex){error.Text=L("Check filter ranges: ","تحقق من نطاق التصفية: ")+ex.Message;}
        }
        form.Children.Add(Strip(FileButton(L("Apply filters","تطبيق التصفية"),Apply,true),FileButton(L("Reset advanced filters","إعادة تعيين التصفية المتقدمة"),()=>{
            types.SelectedIndex=0;minimum.Text="";maximum.Text="";period.SelectedIndex=0;Apply();
        })));
        return expander;
    }
}
