using Ouzen.WindowLayouts;

namespace Ouzen;

internal sealed partial class MainWindow
{
    WindowLayoutService.Layout[]? savedWindowLayouts;
    WindowLayoutService.Undo[] layoutUndo=[];
    bool layoutLoading;
    string LayoutPath => Path.Combine(Library.Root,"WindowLayouts","layouts.json");
    string LayoutMode(string m)=>m switch{"study"=>L("Study","الدراسة"),"gaming"=>L("Gaming","الألعاب"),_=>L("Work","العمل")};
    async Task LoadWindowLayouts()
    {
        if(layoutLoading||savedWindowLayouts!=null)return;
        layoutLoading=true;
        try{savedWindowLayouts=await Task.Run(()=>WindowLayoutService.Load(LayoutPath));}
        finally{layoutLoading=false;if(!closed&&vm.Page=="profiles")Draw();}
    }
    string LayoutWindowDescription(WindowLayoutService.Window w)=>Path.GetFileName(w.Executable)+" — "+w.Title;
    async Task CaptureWindowLayout()
    {
        var open=await Task.Run(WindowLayoutService.Discover);
        var candidates=open.Where(w=>WindowLayoutService.Normalize(w.Bounds,w.Work)!=null).ToArray();
        if(candidates.Length==0){Warn(L("No eligible normal visible windows. Unmaximize the windows and move them into a monitor work area first.",
            "لا توجد نوافذ عادية ظاهرة مؤهلة. ألغِ التكبير وضع النوافذ داخل مساحة شاشة واحدة أولًا."));return;}
        var form=Stack(10);
        var name=new TextBox{Header=L("Workspace name","اسم مساحة العمل"),MaxLength=64,PlaceholderText=L("e.g. Morning study","مثل: دراسة الصباح")};
        var mode=new ComboBox{Header=L("Category","الفئة"),ItemsSource=Ar?new[]{"الدراسة","العمل","الألعاب"}:new[]{"Study","Work","Gaming"},SelectedIndex=0};
        form.Children.Add(name);form.Children.Add(mode);
        form.Children.Add(Hint(L("Choose only the visible windows you want to remember. No window moves during capture. The programs must already be open later; this does not save or reopen their documents.",
            "اختر فقط النوافذ الظاهرة التي تريد حفظ ترتيبها. لن تتحرك أي نافذة أثناء الحفظ. يجب أن تكون البرامج مفتوحة عند الاستعادة؛ لا تُحفظ مستنداتها ولا تُفتح تلقائيًا.")));
        var checks=new List<(CheckBox Box,WindowLayoutService.Window Win)>();
        foreach(var w in candidates){
            var check=new CheckBox{Content=LayoutWindowDescription(w),IsChecked=false};
            Tip(check,w.Executable);form.Children.Add(check);checks.Add((check,w));
        }
        if(!await Dialog(L("Save selected window positions","حفظ أماكن النوافذ المحددة"),form,L("Save layout","حفظ الترتيب")))return;
        var selected=checks.Where(p=>p.Box.IsChecked==true).Select(p=>p.Win).ToArray();
        string tag=mode.SelectedIndex switch{0=>"study",2=>"gaming",_=>"work"};
        var captured=WindowLayoutService.Create(name.Text,tag,selected);
        var previous=savedWindowLayouts??[];
        if(previous.Length>=WindowLayoutService.MaxLayouts)throw new IOException(L("Up to 12 saved workspaces. Remove one first.","يمكن حفظ 12 مساحة عمل. أزل واحدة أولًا."));
        if(previous.Any(x=>string.Equals(x.Name,captured.Name,StringComparison.OrdinalIgnoreCase)))throw new IOException(L("Choose a unique name; nothing was replaced.","اختر اسمًا فريدًا؛ لم يُستبدل شيء."));
        var next=previous.Append(captured).ToArray();
        await Task.Run(()=>WindowLayoutService.Save(LayoutPath,next));savedWindowLayouts=next;
        Draw();Warn(L("Window positions saved locally.","حُفظت أماكن النوافذ محليًا."),true);
    }
    async Task RestoreWindowLayout(WindowLayoutService.Layout layout)
    {
        var matches=await Task.Run(()=>WindowLayoutService.Preview(layout));
        if(matches.Length==0){Warn(L("No unique already-open matching windows on the saved monitors. Nothing was moved.",
            "لا توجد نوافذ مفتوحة مطابقة وفريدة على الشاشات المحفوظة. لم تتحرك أي نافذة."));return;}
        var form=Stack(9);
        form.Children.Add(Hint(L($"{matches.Length} of {layout.Windows.Length} saved windows match. Select the ones you want to move. Missing, elevated, ambiguous, minimized, maximized or changed windows are skipped. No application is launched.",
            $"تطابقت {matches.Length} من {layout.Windows.Length} نافذة محفوظة. اختر ما تريد نقله. تُتجاوز النوافذ المفقودة أو المرتفعة الصلاحية أو المتشابهة أو المصغّرة أو المكبرة أو المتغيرة. لن يُشغّل أي برنامج.")));
        var choices=new List<(CheckBox Box,WindowLayoutService.Match Match)>();
        foreach(var m in matches){
            var target=m.Target;
            string text=LayoutWindowDescription(m.Live)+"\n"+m.Saved.Monitor+"  •  "+target.Width+" × "+target.Height;
            var checkbox=new CheckBox{Content=text,IsChecked=false};
            Tip(checkbox,m.Live.Executable);form.Children.Add(checkbox);choices.Add((checkbox,m));
        }
        if(!await Dialog(L("Restore selected windows","استعادة النوافذ المحددة"),form,L("Move selected windows","نقل النوافذ المحددة")))return;
        var selected=choices.Where(x=>x.Box.IsChecked==true).Select(x=>x.Match).ToArray();
        if(selected.Length==0){Warn(L("No windows selected. Nothing was moved.","لم تُحدد نوافذ. لم يتحرك شيء."));return;}
        var result=await Task.Run(()=>WindowLayoutService.Restore(layout,selected));
        if(result.UndoEntries.Length>0)layoutUndo=result.UndoEntries;
        Draw();Warn(L($"Moved {result.Moved}; skipped {result.Skipped}. Undo is available until this window closes.",
            $"تم نقل {result.Moved}؛ وتم تجاوز {result.Skipped}. التراجع متاح حتى إغلاق هذه الواجهة."),result.Moved>0);
    }
    async Task UndoWindowLayout()
    {
        if(layoutUndo.Length==0)return;
        var previous=layoutUndo;
        if(!await Confirm(L("Return only windows still at the last restored positions? Windows changed by you, closed or on different monitors will not be moved.",
            "إعادة النوافذ التي ما زالت في أماكن آخر استعادة فقط؟ لن تُنقل النوافذ التي غيّرتها أو أغلقتها أو تغيّرت شاشاتها.")))return;
        var result=await Task.Run(()=>WindowLayoutService.UndoLast(previous));
        layoutUndo=result.UndoEntries;Draw();
        Warn(L($"Restored {result.Moved}; skipped {result.Skipped}.", $"أُعيدت {result.Moved} نافذة؛ وتم تجاوز {result.Skipped}."),result.Moved>0);
    }
    // Call once from Smart Profiles, distinct from profile customization and organizer state.
    void WindowLayoutsSection()
    {
        var p=Section(L("Saved window workspaces","مساحات عمل النوافذ المحفوظة"),
            L("Remember selected window positions for study, work or gaming. Restore is always manual and only moves running, matched windows.",
                "احفظ أماكن نوافذ محددة للدراسة أو العمل أو الألعاب. الاستعادة يدوية دائمًا ولا تنقل إلا النوافذ المفتوحة والمطابقة."));
        if(savedWindowLayouts==null){
            p.Children.Add(Hint(L("Reading local layouts…","جارٍ قراءة الترتيبات المحلية…")));_=LoadWindowLayouts();return;
        }
        var undo=Btn(L("Undo last placement","التراجع عن آخر توزيع"),UndoWindowLayout);
        undo.IsEnabled=layoutUndo.Length>0;
        p.Children.Add(Strip(Btn(L("Capture window positions","حفظ أماكن النوافذ"),CaptureWindowLayout,true,"\uE74E"),undo));
        foreach(var layout in savedWindowLayouts){
            p.Children.Add(Txt(layout.Name+" · "+LayoutMode(layout.Mode),16,true));
            p.Children.Add(Hint(L($"{layout.Windows.Length} saved positions",$"{layout.Windows.Length} مواضع محفوظة")));
            p.Children.Add(Strip(Btn(L("Preview & restore","معاينة واستعادة"),()=>RestoreWindowLayout(layout)),
                Btn(L("Remove saved layout","إزالة الترتيب المحفوظ"),async()=>{
                    if(!await Confirm(L("Remove only this saved layout? Your files and current window positions remain unchanged.",
                        "إزالة هذا الترتيب المحفوظ فقط؟ تبقى ملفاتك ومواقع النوافذ الحالية كما هي.")))return;
                    var rest=(savedWindowLayouts??[]).Where(w=>!ReferenceEquals(w,layout)).ToArray();
                    await Task.Run(()=>WindowLayoutService.Save(LayoutPath,rest));savedWindowLayouts=rest;Draw();
                })));
        }
        p.Children.Add(Hint(L("System, elevated, hidden, minimized and maximized windows are ignored. Only exact unique titles and executable paths match. If a monitor is missing, its windows are skipped. Nothing starts automatically.",
            "تُستبعد نوافذ النظام والصلاحيات المرتفعة والمخفية والمصغّرة والمكبّرة. تُطابق العناوين الفريدة والمسارات التنفيذية بدقة. تُتجاوز نوافذ الشاشات غير الموجودة. لا يبدأ شيء تلقائيًا.")));
    }
}
