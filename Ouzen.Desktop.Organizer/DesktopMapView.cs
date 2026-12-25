using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace Ouzen;

internal sealed partial class MainWindow
{
    sealed record DesktopMapNativeMove(string Key,DesktopMapLogic.Box From,DesktopMapLogic.Box? To);
    sealed record DesktopMapUndo(Arr Topology,Arr Changes,string FenceId="",DesktopMapLogic.Box From=default,DesktopMapLogic.Box To=default,DesktopMapNativeMove[]? Native=null);
    DesktopMapUndo? desktopMapUndo;
    string desktopMapFeedback="";
    bool desktopMapFeedbackSuccess;

    void RememberDesktopMapFeedback(string message,bool success)
    {
        desktopMapFeedback=message;
        desktopMapFeedbackSuccess=success;
    }

    string DesktopMapKind(DesktopMapLogic.Card c)=>c.Kind switch{
        "widgets"=>L("Widget","ويدجت"),"docks"=>L("Dock","الشريط"),"fence"=>L("Fence","لوحة أوزن"),_=>L("Panel","مجموعة")};
    string DesktopMapMode(string id)=>id switch{
        "study"=>L("Study","الدراسة"),"work"=>L("Work","العمل"),"gaming"=>L("Gaming","الألعاب"),
        "minimal"=>L("Minimal","البسيط"),_=>L("Manual layout","ترتيب يدوي")};
    string DesktopMapDescription(string id)=>id switch{
        "study"=>L("Focus tools toward a reading edge, shortcuts on the side.","أدوات التركيز على طرف القراءة والاختصارات جانبًا."),
        "work"=>L("Rows of work tools, with the dock on the opposite side.","صفوف أدوات العمل والشريط في الجانب المقابل."),
        "gaming"=>L("Move monitoring cards toward the edge; keep the center clear where possible.","بطاقات المراقبة عند الحافة ووسط الشاشة فارغ قدر الإمكان."),
        _=>L("Wider gaps, peripheral cards and a bottom dock.","مسافات أوسع وبطاقات عند الأطراف وشريط سفلي.")};
    void DesktopMapSection()
    {
        var card=Section(L("Desktop Layout Studio","استوديو ترتيب سطح المكتب"),L(
            "Preview actual visible Ouzen windows across connected displays. Drag cards into place and apply only when ready.",
            "عاين عناصر أوزن الظاهرة فعلًا على الشاشات المتصلة، واسحب البطاقات ثم طبّق عند انتهاء الترتيب."));
        var open=Btn(L("Open monitor editor","فتح محرّر الشاشات"),()=>OpenDesktopMap("manual"),true,"\uE7F4");
        AutomationProperties.SetAutomationId(open,"Ouzen.DesktopMap.Open");
        var undo=Btn(L("Undo last layout","تراجع عن آخر ترتيب"),UndoDesktopMap,false,"\uE7A7");
        AutomationProperties.SetAutomationId(undo,"Ouzen.DesktopMap.Undo");
        undo.IsEnabled=desktopMapUndo!=null&&!vm.Safe;
        open.IsEnabled=!vm.Safe;
        card.Children.Add(Strip(open,undo));
        if(desktopMapFeedback.Length>0){
            var feedback=Txt(L("Last action: ","آخر إجراء: ")+desktopMapFeedback,13,true,desktopMapFeedbackSuccess?WorkspaceAccent:fg,true);
            AutomationProperties.SetAutomationId(feedback,"Ouzen.DesktopMap.LastResult");
            card.Children.Add(Pair(feedback,Symbol(desktopMapFeedbackSuccess?"\uE73E":"\uE946",16,
                desktopMapFeedbackSuccess?WorkspaceAccent:muted),8));
        }
        card.Children.Add(Txt(L("Ready-made layout templates","قوالب ترتيب جاهزة"),16,true));
        var choices=new List<UIElement>();
        foreach(var id in new[]{"study","work","gaming","minimal"})
        {
            var glyph=id switch{"study"=>"\uE82D","work"=>"\uE821","gaming"=>"\uE7FC",_=>"\uE91F"};
            var box=Stack(7);
            box.Children.Add(Pair(Txt(DesktopMapMode(id),15,true),Symbol(glyph,21,WorkspaceAccent)));
            box.Children.Add(Hint(DesktopMapDescription(id)));
            var btn=Btn(L("Preview template","معاينة القالب"),()=>OpenDesktopMap(id),false,"\uE890");
            AutomationProperties.SetAutomationId(btn,"Ouzen.DesktopMap.Template."+id);
            btn.HorizontalAlignment=HorizontalAlignment.Stretch;
            btn.IsEnabled=!vm.Safe;
            box.Children.Add(btn);choices.Add(Box(box,13));
        }
        card.Children.Add(Across(choices,WidthAvailable>=670?2:1,8));
        card.Children.Add(Hint(L(
            "Templates reposition existing Ouzen widgets, floating docks and groups only. They do not delete, hide, launch or create applications or files. Organizer fences move individually; locked, dynamic, hidden and replacement taskbar items are not moved.",
            "تعيد القوالب توزيع ويدجت أوزن والأشرطة العائمة والمجموعات الموجودة فقط. لا تحذف أو تخفي أو تشغّل أو تنشئ تطبيقات أو ملفات. تُنقل لوحات أوزن فرادى؛ لا تتحرك العناصر المقفلة والديناميكية والمخفية وشريط المهام البديل.")));
    }
    async Task<DesktopMapLogic.Session> ReadDesktopMap()
    {
        var data=await Pipe.Ask(new(){{"cmd","desktopMap"}});
        var session=DesktopMapLogic.Parse(data);
        if(!session.Ready)throw new InvalidOperationException(L("Displays are changing or safe mode is active. Refresh and try again.","تتغير الشاشات أو الوضع الآمن مفعّل. حدّث الحالة ثم أعد المحاولة."));
        if(session.OrganizerReady)
            DesktopMapLogic.IncludeFences(session,OrganizerArray(await OrganizerCli("fence","list")));
        if(session.Cards.Count>256)throw new InvalidOperationException(L("Too many panels for a safe preview.","عدد اللوحات كبير جدًا للمعاينة الآمنة."));
        return session;
    }
    static bool DesktopMapSame(DesktopMapLogic.Session before,DesktopMapLogic.Session fresh)
    {
        if(before.Revision!=fresh.Revision||!Node.DeepEquals(before.Topology,fresh.Topology)||
            before.OrganizerReady!=fresh.OrganizerReady||before.Cards.Count!=fresh.Cards.Count)return false;
        // Locked/unstable panels need not be unique (synthetic overlays), but the
        // multiset of their actual geometry must not change during the preview.
        return before.Cards.Select(c=>(c.Key,c.Original,c.Editable)).OrderBy(x=>x.Key,StringComparer.Ordinal)
            .ThenBy(x=>x.Original.X).ThenBy(x=>x.Original.Y).ThenBy(x=>x.Original.W).ThenBy(x=>x.Original.H)
            .SequenceEqual(fresh.Cards.Select(c=>(c.Key,c.Original,c.Editable)).OrderBy(x=>x.Key,StringComparer.Ordinal)
            .ThenBy(x=>x.Original.X).ThenBy(x=>x.Original.Y).ThenBy(x=>x.Original.W).ThenBy(x=>x.Original.H));
    }
    async Task OpenDesktopMap(string template)
    {
        if(modal)return;
        var session=await ReadDesktopMap();
        if(template!="manual")DesktopMapLogic.Template(session,template,Ar);
        if(session.Cards.Count==0)
        {
            Warn(L("No visible desktop items to arrange. Enable widgets, docks or groups first.","لا توجد عناصر ظاهرة لترتيبها. فعّل الويدجت أو الشريط أو المجموعات أولًا."));
            return;
        }
        var available=Math.Clamp(root.ActualWidth-112,320,900);
        var form=Stack(11);
        form.Width=Math.Max(272,available-80);
        form.Children.Add(Hint(L("The map follows real physical monitor positions, including screens to the left or above the primary display. Preview edits stay local until Apply.",
            "تتبع الخريطة المواقع الفعلية للشاشات بما فيها الشاشات يسار الرئيسية أو أعلاها. تبقى تغييرات المعاينة محلية حتى تضغط تطبيق.")));
        if(template!="manual")form.Children.Add(Hint(DesktopMapDescription(template)));
        var summary=Txt("",13,true,WorkspaceAccent,true);
        AutomationProperties.SetAutomationId(summary,"Ouzen.DesktopMap.Summary");
        var notice=Hint("");
        AutomationProperties.SetAutomationId(notice,"Ouzen.DesktopMap.Notice");
        var bounds=session.Bounds;
        double ratio=Math.Min((form.Width-22)/Math.Max(1,bounds.W),330d/Math.Max(1,bounds.H));
        var canvas=new Canvas{Width=Math.Max(1,bounds.W*ratio),Height=Math.Max(1,bounds.H*ratio),
            HorizontalAlignment=HorizontalAlignment.Center,FlowDirection=FlowDirection.LeftToRight,Background=Brush(elevated)};
        AutomationProperties.SetAutomationId(canvas,"Ouzen.DesktopMap.Canvas");
        double X(double value)=>(value-bounds.X)*ratio;
        double Y(double value)=>(value-bounds.Y)*ratio;
        void Locate(FrameworkElement element,DesktopMapLogic.Box r,double min=1)
        {
            Canvas.SetLeft(element,X(r.X));Canvas.SetTop(element,Y(r.Y));
            element.Width=Math.Max(min,r.W*ratio);element.Height=Math.Max(min,r.H*ratio);
        }
        foreach(var d in session.Displays)
        {
            var frame=new Border{Background=Brush(light?"#E0E6EA":"#24313D"),BorderBrush=Brush(d.Primary?WorkspaceAccent:border),
                BorderThickness=new Thickness(d.Primary?1.8:1),CornerRadius=new CornerRadius(6),IsHitTestVisible=false};
            Locate(frame,d.Bounds);canvas.Children.Add(frame);
            var work=new Border{Background=Brush(surface),BorderBrush=Brush(border),BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(4),IsHitTestVisible=false};
            Locate(work,d.Work);canvas.Children.Add(work);
            string label=L($"Display {Array.IndexOf(session.Displays,d)+1}",$"شاشة {Array.IndexOf(session.Displays,d)+1}")+
                (d.Primary?L(" · Primary"," · الرئيسية"):"")+ $"  {d.Bounds.W}×{d.Bounds.H}";
            var name=Txt(label,10,true,muted);name.IsHitTestVisible=false;
            Canvas.SetLeft(name,X(d.Bounds.X)+5);Canvas.SetTop(name,Y(d.Bounds.Y)+3);
            canvas.Children.Add(name);
        }
        var mapFrame=new Border{Background=Brush(elevated),BorderBrush=Brush(border),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(12),Padding=new Thickness(8),Child=canvas,FlowDirection=FlowDirection.LeftToRight};
        // The live stage summary sits above the map, where it remains
        // visible while inspecting the actual monitor geometry.
        form.Children.Add(summary);
        form.Children.Add(mapFrame);
        form.Children.Add(notice);

        var editable=session.Cards.Where(c=>c.Editable).ToArray();
        var selector=new ComboBox{Header=L("Select an item (keyboard alternative)","اختر عنصرًا (بديل لوحة المفاتيح)"),
            ItemsSource=editable.Select(c=>DesktopMapKind(c)+" · "+c.Name).ToArray(),SelectedIndex=editable.Length>0?0:-1,
            HorizontalAlignment=HorizontalAlignment.Stretch,IsEnabled=editable.Length>0};
        AutomationProperties.SetAutomationId(selector,"Ouzen.DesktopMap.Item");
        form.Children.Add(selector);
        var screenPick=new ComboBox{Header=L("Move to display","نقل إلى شاشة"),
            ItemsSource=session.Displays.Select((d,i)=>L($"Display {i+1}",$"شاشة {i+1}")+$" · {d.Bounds.W}×{d.Bounds.H}").ToArray(),
            SelectedIndex=0,HorizontalAlignment=HorizontalAlignment.Stretch,IsEnabled=editable.Length>0};
        AutomationProperties.SetAutomationId(screenPick,"Ouzen.DesktopMap.Display");
        form.Children.Add(screenPick);
        var visuals=new Dictionary<DesktopMapLogic.Card,Border>();
        DesktopMapLogic.Card? drag=null;Point grab=default;
        ContentDialog? dialog=null;
        DesktopMapLogic.Card? Selected()=>selector.SelectedIndex>=0&&selector.SelectedIndex<editable.Length?editable[selector.SelectedIndex]:null;
        void Update(DesktopMapLogic.Card? moved=null)
        {
            var selected=Selected();
            foreach(var (c,element) in visuals)
            {
                if(moved!=null&&moved!=c)continue;
                Locate(element,c.Current);
                element.BorderThickness=new Thickness(ReferenceEquals(selected,c)?2:1);
                element.BorderBrush=Brush(ReferenceEquals(selected,c)?WorkspaceAccent:c.Changed?"#28A783":border);
            }
            int count=session.Cards.Count(c=>c.Changed);
            summary.Text=L($"{count} staged · {session.Cards.Count} visible · {editable.Length} movable",
                $"{count} تغيير للمعاينة · {session.Cards.Count} ظاهر · {editable.Length} قابل للنقل");
            AutomationProperties.SetName(summary,summary.Text);
            if(dialog!=null)dialog.IsPrimaryButtonEnabled=count>0;
        }
        bool Move(DesktopMapLogic.Card c,DesktopMapLogic.Display display,double x,double y,string? side=null)
        {
            var last=c.Current;bool wasChanged=c.Changed;
            bool changed=DesktopMapLogic.TryMove(session,c,display,x,y,side);
            string nextNotice=changed
                ?L("Preview updated. Press Apply layout to save.","تحدّثت المعاينة. اضغط تطبيق التخطيط للحفظ.")
                :L("This position overlaps another item, does not fit, or mixes separate layout engines. Reset the preview if switching engines.",
                    "يتداخل الموضع مع عنصر آخر أو لا يتّسع أو يجمع محركي ترتيب مختلفين. أعد ضبط المعاينة عند تبديل المحرك.");
            // Pointer moves can arrive at high frequency. Do not request the
            // same text layout repeatedly while the position remains valid.
            if(notice.Text!=nextNotice)notice.Text=nextNotice;
            if(changed&&(last!=c.Current||wasChanged!=c.Changed))Update(c);
            return changed;
        }
        int number=0;
        foreach(var c in session.Cards)
        {
            number++;
            // Keep the actual geometry proportional, rather than draw a generic card.
            var color=c.Kind switch{"widgets"=>WorkspaceAccent,"docks"=>"#4678CD","fence"=>"#9475C9",_=>"#D59B45"};
            var label=Txt(number.ToString(CultureInfo.InvariantCulture),10,true,OnFill(color));label.IsHitTestVisible=false;
            var b=new Border{Background=Brush(color,c.Editable?(byte)230:(byte)115),
                CornerRadius=new CornerRadius(4),BorderBrush=Brush(border),BorderThickness=new Thickness(1),
                Child=label,FlowDirection=FlowDirection.LeftToRight,IsHitTestVisible=c.Editable};
            Tip(b,DesktopMapKind(c)+" · "+c.Name+(c.Editable?"":L(" · Fixed"," · ثابت")));
            AutomationProperties.SetAutomationId(b,"Ouzen.DesktopMap.Card."+number.ToString(CultureInfo.InvariantCulture));
            visuals[c]=b;Locate(b,c.Current);canvas.Children.Add(b);
            if(!c.Editable)continue;
            b.PointerPressed+=(_,args)=>{
                if(!args.GetCurrentPoint(b).Properties.IsLeftButtonPressed)return;
                if(!b.CapturePointer(args.Pointer))return;
                selector.SelectedIndex=Array.IndexOf(editable,c);
                var p=args.GetCurrentPoint(canvas).Position;
                grab=new Point(p.X-X(c.Current.X),p.Y-Y(c.Current.Y));drag=c;
                Canvas.SetZIndex(b,1000);args.Handled=true;
            };
            b.PointerMoved+=(_,args)=>{
                if(!ReferenceEquals(drag,c))return;
                var p=args.GetCurrentPoint(canvas).Position;
                var px=p.X/ratio+bounds.X;var py=p.Y/ratio+bounds.Y;
                var display=session.Screen(px,py);
                if(display!=null)
                    Move(c,display,(p.X-grab.X)/ratio+bounds.X,(p.Y-grab.Y)/ratio+bounds.Y,
                        c.Kind=="docks"?DesktopMapLogic.NearestSide(display,px,py):null);
                args.Handled=true;
            };
            b.PointerReleased+=(_,args)=>{
                if(!ReferenceEquals(drag,c))return;
                drag=null;b.ReleasePointerCapture(args.Pointer);Canvas.SetZIndex(b,0);args.Handled=true;
            };
            b.PointerCaptureLost+=(_,_)=>{if(ReferenceEquals(drag,c))drag=null;Canvas.SetZIndex(b,0);};
            b.PointerCanceled+=(_,_)=>{if(ReferenceEquals(drag,c))drag=null;Canvas.SetZIndex(b,0);};
        }
        selector.SelectionChanged+=(_,_)=>{
            if(Selected() is {} c){
                screenPick.SelectedIndex=Math.Max(0,Array.FindIndex(session.Displays,d=>d.Id==c.Monitor));
                Update();
            }
        };
        void Nudge(int dx,int dy)
        {
            if(Selected() is not {} c||session.On(c) is not {} d)return;
            if(c.Kind=="docks")
            {
                string side=dx<0?"left":dx>0?"right":dy<0?"top":"bottom";
                Move(c,d,c.Current.X,c.Current.Y,side);
            }
            else Move(c,d,c.Current.X+d.Px(dx*24),c.Current.Y+d.Px(dy*24));
        }
        Button MoveBtn(string name,string id,Action action,string? glyph=null)
        {
            var b=Act(name,action,false,glyph);b.IsEnabled=editable.Length>0;
            AutomationProperties.SetAutomationId(b,"Ouzen.DesktopMap."+id);return b;
        }
        form.Children.Add(Strip(MoveBtn(L("Left","يسار"),"Left",()=>Nudge(-1,0),"\uE76B"),
            MoveBtn(L("Right","يمين"),"Right",()=>Nudge(1,0),"\uE76C"),
            MoveBtn(L("Up","أعلى"),"Up",()=>Nudge(0,-1),"\uE70E"),
            MoveBtn(L("Down","أسفل"),"Down",()=>Nudge(0,1),"\uE70D"),
            MoveBtn(L("Move display","نقل الشاشة"),"MoveDisplay",()=>{
                if(Selected() is not {} c||screenPick.SelectedIndex<0)return;
                var d=session.Displays[screenPick.SelectedIndex];var size=DesktopMapLogic.Shape(c,d);
                Move(c,d,d.Work.X+(d.Work.W-size.W)/2d,d.Work.Y+(d.Work.H-size.H)/2d,
                    c.Kind=="docks"?c.After.S("side","bottom"):null);})));
        var reset=Act(L("Reset preview","إعادة المعاينة"),()=>{
            session.Reset();notice.Text=L("No changes saved.","لم تُحفظ تغييرات.");Update();
        },false,"\uE72C");
        AutomationProperties.SetAutomationId(reset,"Ouzen.DesktopMap.Reset");
        form.Children.Add(reset);
        form.Children.Add(Hint(L("Floating docks snap to a screen edge. Manual widget placement turns off automatic grid positioning for that card. Existing Organizer fences can move one at a time; their content is not changed. Fixed items appear faded.",
            "تلتصق الأشرطة العائمة بحافة الشاشة. يوقف الوضع اليدوي الشبكة التلقائية للبطاقة نفسها. يمكن نقل لوحة أوزن واحدة في كل مرة دون تغيير محتواها. تظهر العناصر الثابتة بلون باهت.")));
        dialog=new ContentDialog{XamlRoot=root.XamlRoot,Title=L("Desktop Layout Studio","استوديو ترتيب سطح المكتب")+" · "+DesktopMapMode(template),
            Foreground=Brush(fg),Background=Brush(surface),BorderBrush=Brush(border),FlowDirection=Reading,
            Content=new ScrollViewer{Content=form,MaxHeight=Math.Max(185,root.ActualHeight-245),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Auto},
            PrimaryButtonText=L("Apply layout","تطبيق التخطيط"),CloseButtonText=L("Cancel","إلغاء"),
            DefaultButton=ContentDialogButton.Close,RequestedTheme=root.RequestedTheme};
        dialog.Resources["ContentDialogMaxWidth"]=available;
        AutomationProperties.SetAutomationId(dialog,"Ouzen.DesktopMap.Dialog");
        dialog.Opened+=(_,_)=>AnimatePopup(dialog.Content as FrameworkElement);
        Update();
        modal=true;
        ContentDialogResult result;
        try{result=await dialog.ShowAsync();}finally{modal=false;}
        if(result!=ContentDialogResult.Primary||!session.Cards.Any(c=>c.Changed))return;
        await ApplyDesktopMap(session);
    }
    async Task ApplyDesktopMap(DesktopMapLogic.Session staged)
    {
        var fresh=await ReadDesktopMap();
        if(!DesktopMapSame(staged,fresh))throw new InvalidOperationException(L("The desktop changed during preview. No changes were made. Reopen the map.",
            "تغيّر سطح المكتب أثناء المعاينة. لم تتغير أي إعدادات. افتح الخريطة مجددًا."));
        var peco=staged.Cards.Where(c=>c.Changed&&c.IsPeco).ToArray();
        var changes=staged.Changes();
        if(peco.Length==1&&changes.Count==0)
        {
            var c=peco[0];var wanted=c.Current;
            await MoveFenceMap(c.Id,wanted);
            var after=await ReadDesktopMap();
            var actual=after.Cards.FirstOrDefault(x=>x.IsPeco&&x.Id==c.Id);
            if(actual!=null&&actual.Original!=c.Original)
                desktopMapUndo=new(staged.Topology,new Arr(),c.Id,c.Original,actual.Original);
            bool applied=actual?.Original==wanted;
            string fenceResultMessage=applied?L("Fence position saved.","حُفظ موقع اللوحة."):
                L("The organizer adjusted the final position. Review the map.","عدّل المنظّم الموضع النهائي. راجع الخريطة.");
            RememberDesktopMapFeedback(fenceResultMessage,applied);
            await vm.Read();Draw();
            Warn(fenceResultMessage,applied);
            return;
        }
        if(peco.Length>0||changes.Count==0)throw new InvalidOperationException("Invalid layout transaction");
        var reply=await Pipe.Ask(new(){{"cmd","desktopMapApply"},{"revision",staged.Revision},
            {"topology",staged.Topology.DeepClone()},{"changes",changes.DeepClone()}});
        var afterNative=DesktopMapLogic.Parse(reply);
        var inverses=new Arr();
        foreach(var change in changes.OfType<Obj>())
            inverses.Add(new Obj{{"kind",change.S("kind")},{"id",change.S("id")},
                {"before",change["after"]!.DeepClone()},{"after",change["before"]!.DeepClone()}});
        desktopMapUndo=new(staged.Topology,inverses,Native:staged.Cards.Where(c=>c.Changed).Select(c=>new DesktopMapNativeMove(
            c.Key,c.Original,afterNative.Cards.Find(a=>a.Key==c.Key)?.Original)).ToArray());
        var accepted=staged.Cards.Where(c=>c.Changed).All(c=>afterNative.Cards.Any(a=>a.Key==c.Key&&
            Node.DeepEquals(a.Before,c.After)&&a.Original==c.Current));
        string resultMessage=accepted?L($"{changes.Count} desktop positions saved. Undo is available.",$"حُفظ {changes.Count} موضع. التراجع متاح."):
            L("Settings saved; final visible geometry differs from the preview. Review the map; Undo is available.",
                "حُفظت الإعدادات لكن المواقع النهائية تختلف عن المعاينة. راجع الخريطة؛ التراجع متاح.");
        RememberDesktopMapFeedback(resultMessage,accepted);
        await vm.Read();Draw();
        Warn(resultMessage,accepted);
    }
    async Task MoveFenceMap(string id,DesktopMapLogic.Box wanted)
    {
        if(!Guid.TryParse(id,out _))throw new InvalidOperationException("Fence identity");
        await OrganizerCli("fence","move",id,"--rect",FormattableString.Invariant($"{wanted.X},{wanted.Y},{wanted.W},{wanted.H}"));
        await LoadOrganizerPanels(false);
    }
    async Task UndoDesktopMap()
    {
        if(desktopMapUndo is not {} undo)return;
        if(!await Confirm(L("Restore the last layout only if its items and displays are still unchanged?","استعادة آخر ترتيب فقط إذا ظلت عناصره وشاشاته دون تغيير؟")))return;
        var session=await ReadDesktopMap();
        if(!Node.DeepEquals(session.Topology,undo.Topology))
            throw new InvalidOperationException(L("Displays changed. Nothing was restored.","تغيّرت الشاشات. لم تتم الاستعادة."));
        if(undo.FenceId.Length>0)
        {
            var fence=session.Cards.SingleOrDefault(c=>c.IsPeco&&c.Id==undo.FenceId&&c.Editable&&c.Original==undo.To);
            if(fence==null||session.Cards.Any(c=>c!=fence&&undo.From.Overlaps(c.Original)))
                throw new InvalidOperationException(L("Fence placement changed or its original location is occupied.","تغيّر موضع اللوحة أو أصبح موقعها الأصلي مشغولًا."));
            await MoveFenceMap(fence.Id,undo.From);
            var after=await ReadDesktopMap();
            if(!after.Cards.Any(c=>c.IsPeco&&c.Id==fence.Id&&c.Original==undo.From))
                throw new InvalidOperationException(L("Organizer adjusted the restored location. Check the map.","عدّل المنظّم الموقع المستعاد. راجع الخريطة."));
        }
        else
        {
            var moved=undo.Native??[];
            if(moved.Length==0||moved.Any(m=>m.To==null||!session.Cards.Any(c=>c.Key==m.Key&&c.Editable&&c.Original==m.To.Value)||
                session.Cards.Any(c=>!moved.Any(other=>other.Key==c.Key)&&m.From.Overlaps(c.Original))))
                throw new InvalidOperationException(L("An item moved or an original position is occupied; nothing was restored.","تحرك عنصر أو أصبح موضعه الأصلي مشغولًا؛ لم تتم الاستعادة."));
            var reply=await Pipe.Ask(new(){{"cmd","desktopMapApply"},{"revision",session.Revision},
                {"topology",session.Topology.DeepClone()},{"changes",undo.Changes.DeepClone()}});
            var actual=DesktopMapLogic.Parse(reply);
            if(!undo.Changes.OfType<Obj>().All(change=>actual.Cards.Any(c=>c.Kind==change.S("kind")&&c.Id==change.S("id")&&Node.DeepEquals(c.Before,change["after"]))))
                throw new InvalidOperationException(L("Settings restored but some windows are not visible. Check the desktop.","أُعيدت الإعدادات ولكن بعض النوافذ غير ظاهرة. راجع سطح المكتب."));
        }
        desktopMapUndo=null;
        string resultMessage=L("Last layout restored.","أُعيد آخر ترتيب.");
        RememberDesktopMapFeedback(resultMessage,true);
        await vm.Read();Draw();
        Warn(resultMessage,true);
    }
}
