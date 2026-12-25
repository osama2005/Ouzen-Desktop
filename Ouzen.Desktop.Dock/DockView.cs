using System.Text.Json.Nodes;
using Windows.Storage.FileProperties;
using Microsoft.UI.Xaml.Hosting;

namespace Ouzen;

internal sealed partial class MainWindow
{
    Obj? dockDraftOnTabChange;
    readonly Dictionary<string,BitmapImage> iconCache=new(StringComparer.OrdinalIgnoreCase);
    FrameworkElement ItemIcon(string path,double size)
    {
        var g=new Grid{Height=size,Width=size};
        bool web=path.StartsWith("https:",StringComparison.OrdinalIgnoreCase)||path.StartsWith("http:",StringComparison.OrdinalIgnoreCase);
        bool local=path.Length>3 && path[1]==':' && path[2]=='\\';
        string ext=Path.GetExtension(path).ToLowerInvariant();
        var (icon,color)=web ? ("\uE774","#3CB9E7") : ext switch {
            ".mp3" or ".wav"=>("\uE8D6","#D36FF5"),
            ".jpg" or ".png" or ".jpeg"=>("\uEB9F","#53BC98"),
            ".mp4" or ".mkv"=>("\uE714","#5D86ED"),
            ".exe" or ".lnk"=>("\uECAA","#3898F5"),
            "" when local=>("\uE8B7","#F7C356"),
            _=>("\uE8A5","#7FA6EA")
        };
        var fallback=Symbol(icon,size*.84,color);
        g.Children.Add(fallback);
        Tip(g,web?path:Path.GetFileName(path));
        if(!local)return g;
        void Use(BitmapImage bmp)
        {
            var img=new Image{Source=bmp,Height=size,Width=size,Stretch=Stretch.Uniform};
            g.Children.Add(img);fallback.Visibility=Visibility.Collapsed;
        }
        if(iconCache.TryGetValue(path,out var known))Use(known);
        else
        {
            bool requested=false;
            g.Loaded+=async(_,_)=>{
                if(requested || closed)return;
                requested=true;
                try
                {
                    if(!await Task.Run(()=>File.Exists(path)))return;
                    var file=await StorageFile.GetFileFromPathAsync(path);
                    using var thumb=await file.GetThumbnailAsync(ThumbnailMode.SingleItem,64,ThumbnailOptions.ReturnOnlyIfCached);
                    if(thumb==null||thumb.Size==0||closed||!g.IsLoaded)return;
                    var bmp=new BitmapImage{DecodePixelWidth=64,AutoPlay=false};
                    await bmp.SetSourceAsync(thumb);
                    if(iconCache.Count<72)iconCache[path]=bmp;
                    if(!closed&&g.IsLoaded)Use(bmp);
                }
                catch(Exception ex) when(ex is not OutOfMemoryException) { /* A glyph covers unsupported shell items. */ }
            };
        }
        return g;
    }
    List<string> LocalShortcuts()
    {
        string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var paths=new List<string> {Path.Combine(windows,"explorer.exe"),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(windows,"System32","notepad.exe"),Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            Path.Combine(windows,"System32","mspaint.exe"),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            Path.Combine(windows,"System32","control.exe")};
        return paths.Where(p=>File.Exists(p)||Directory.Exists(p)).Distinct().ToList();
    }
    static string DockLabelMode(Obj dock) => dock.S("labelMode",dock.B("labels")?"always":"hidden") switch {"always"=>"always","hover"=>"hover",_=>"hidden"};
    static bool DockAppPin(string path) => path.StartsWith(@"shell:AppsFolder\",StringComparison.OrdinalIgnoreCase) ||
        (path.Length>3&&path[1]==':'&&path[2]=='\\'&&(Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase)||Path.GetExtension(path).Equals(".lnk",StringComparison.OrdinalIgnoreCase)));
    static IEnumerable<Obj> DockFolderModels(Obj dock) => (dock["appFolders"] as JsonArray??new JsonArray()).OfType<Obj>();
    void DockFolders(Obj active)
    {
        var dockId=active.S("id");var p=Section(L("App folders","مجموعات التطبيقات"),L("Virtual folders combine saved shortcuts in one dock tile. They never move, uninstall or delete applications.","تجمع المجلدات الافتراضية اختصاراتك المحفوظة في أيقونة واحدة، ولا تنقل أو تحذف البرامج."));
        async Task EditFolder(Obj? old)
        {
            var priorId=old?.S("id")??"";var form=Stack(8);var name=Field(form,L("Folder name","اسم المجموعة"),old?.S("name")??"");name.MaxLength=48;
            var reserved=DockFolderModels(active).Where(f=>f.S("id")!=priorId).SelectMany(f=>f.A("items").Select(v=>v?.ToString()??"")).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var selected=(old?.A("items")??new JsonArray()).Select(x=>x?.ToString()??"").ToHashSet(StringComparer.OrdinalIgnoreCase);
            var options=new List<(string Path,CheckBox Box)>();
            foreach(var pin in active.A("items").Select(x=>x?.ToString()??"").Where(DockAppPin).Distinct(StringComparer.OrdinalIgnoreCase).Where(x=>!reserved.Contains(x)).Take(80)){
                var check=new CheckBox{Content=Path.GetFileNameWithoutExtension(pin),IsChecked=selected.Contains(pin)};Tip(check,pin);form.Children.Add(check);options.Add((pin,check));}
            if(options.Count<2){Warn(L("Add at least two ungrouped app shortcuts first.","أضف اختصارَي تطبيق على الأقل من الاختصارات غير المجمّعة."));return;}
            if(!await Dialog(L("App folder","مجموعة تطبيقات"),new ScrollViewer{Content=form,MaxHeight=480},L("Save folder","حفظ المجموعة")))return;
            var title=name.Text.Trim();var paths=options.Where(x=>x.Box.IsChecked==true).Select(x=>x.Path).ToArray();
            if(string.IsNullOrWhiteSpace(title)||System.Text.Encoding.UTF8.GetByteCount(title)>160||paths.Length<2||paths.Length>20){Warn(L("Enter a name and select 2–20 apps.","أدخل اسمًا واختر من تطبيقين إلى ٢٠ تطبيقًا."));return;}
            await Mutate(arr=>{
                var current=arr.OfType<Obj>().SingleOrDefault(x=>x.S("id")==dockId)??throw new InvalidOperationException(L("Dock changed; reopen it.","تغيّر الشريط، أعد فتحه."));
                var folders=current.A("appFolders");var pins=current.A("items").Select(x=>x?.ToString()??"").ToHashSet(StringComparer.OrdinalIgnoreCase);
                var occupied=folders.OfType<Obj>().Where(f=>f.S("id")!=priorId).SelectMany(f=>f.A("items").Select(x=>x?.ToString()??"")).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if(paths.Any(x=>!pins.Contains(x)||occupied.Contains(x)))throw new InvalidOperationException(L("Pinned items changed; reopen the folder.","تغيّرت الاختصارات، أعد فتح المجموعة."));
                var next=new Obj{{"id",old==null?Access.Id():priorId},{"name",title},{"items",new JsonArray(paths.Select(v=>(JsonNode?)JsonValue.Create(v)).ToArray())}};
                if(old==null){if(folders.Count>=12)throw new InvalidOperationException(L("Up to 12 app folders.","يمكن إنشاء ١٢ مجموعة كحد أقصى."));folders.Add(next);}
                else {var existing=folders.OfType<Obj>().SingleOrDefault(f=>f.S("id")==priorId)??throw new InvalidOperationException(L("Folder changed; reopen.","تغيّرت المجموعة، أعد فتحها."));folders[folders.IndexOf(existing)]=next;}
            });
        }
        p.Children.Add(Btn(L("New app folder","مجموعة تطبيقات جديدة"),()=>EditFolder(null),true,"\uE8B7"));
        foreach(var folder in DockFolderModels(active).Take(12)){
            var captured=folder;var id=folder.S("id");var row=Row(4);
            row.Children.Add(IconBtn("\uE70F",L("Edit folder","تعديل المجموعة"),()=>Run(()=>EditFolder(captured))));
            row.Children.Add(IconBtn("\uE711",L("Ungroup (keep shortcuts)","فك المجموعة مع إبقاء الاختصارات"),()=>Run(()=>Mutate(arr=>{
                var current=arr.OfType<Obj>().SingleOrDefault(x=>x.S("id")==dockId);if(current==null)return;var folders=current.A("appFolders");var f=folders.OfType<Obj>().FirstOrDefault(x=>x.S("id")==id);if(f!=null)folders.Remove(f);
            }))));
            p.Children.Add(Pair(Txt(folder.S("name")+" · "+folder.A("items").Count,14,true),row));
        }
    }
    async Task CloneDockDisplay(Obj source)
    {
        var keys=DisplayKeys(false).Skip(1).ToArray();var labels=DisplayNames(false).Skip(1).ToArray();
        if(keys.Length<2){Warn(L("Connect another display to customize its own dock.","صِل شاشة أخرى لتخصيص شريط مستقل لها."));return;}
        var activeScreen=source.S("screen");if(string.IsNullOrEmpty(activeScreen))activeScreen=vm.Displays.OfType<Obj>().FirstOrDefault(v=>v.B("primary"))?.S("id")??keys[0];
        var candidates=keys.Zip(labels).Where(v=>v.First!=activeScreen).ToArray();if(candidates.Length==0)return;
        var form=Stack();var display=Select(form,L("Target display","الشاشة الجديدة"),candidates.Select(x=>x.Second).ToArray(),0);
        if(!await Dialog(L("Copy dock style to another display","نسخ شكل الشريط إلى شاشة أخرى"),form,L("Create independent dock","إنشاء شريط مستقل")))return;
        if(display.SelectedIndex<0||display.SelectedIndex>=candidates.Length)return;
        var copy=source.Copy();copy["id"]=Access.Id();copy["screen"]=candidates[display.SelectedIndex].First;copy["name"]=source.S("name")+" · "+candidates[display.SelectedIndex].Second;
        copy["replaceBar"]=false;copy["desktopOnly"]=true;selectedId=copy.S("id");
        await Mutate(arr=>arr.Add(copy));
    }
    Grid DockPreview(Obj model, double height)
    {
        var stage=new Grid { Height=height,CornerRadius=new(12),Background=Brush(surface),FlowDirection=FlowDirection.LeftToRight };
        stage.Background=Brush(elevated);
        stage.BorderBrush=Brush(border);stage.BorderThickness=new Thickness(1);
        var rail=Row(Math.Clamp(model.I("spacing",14),4,30));
        var dockInk=model.B("replaceBar")?"#FFFFFF":model.S("fg","#F4F5F7");
        var dockFace=model.B("replaceBar")?"modern":model.S("style","modern");
        var tileTone=dockFace switch {"keycaps"=>"#3C4048","ember"=>"#32231C","prism"=>"#FAD7E4",_=>""};
        int dim=Math.Clamp(model.I("icon",42),20,68);
        var pins=model.A("items").Select(v=>v?.ToString()??"").Where(s=>s.Length>0).ToArray();
        var folderRows=DockFolderModels(model).Take(12).Select(f=>(Name:f.S("name"),ID:f.S("id"),Pins:f.A("items").Select(v=>v?.ToString()??"").Where(v=>pins.Contains(v,StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray())).Where(f=>f.Pins.Length>=2).ToArray();
        var emitted=new HashSet<string>(StringComparer.Ordinal);var previewItems=new List<(string Path,string Label,bool Folder)>();
        foreach(var pin in pins){var folder=folderRows.FirstOrDefault(f=>f.Pins.Contains(pin,StringComparer.OrdinalIgnoreCase));
            if(folder.ID!=null){if(emitted.Add(folder.ID))previewItems.Add((pin,folder.Name,true));}else previewItems.Add((pin,"",false));}
        foreach(var item in previewItems.Take(10)){
                var path=item.Path;
                FrameworkElement icon=item.Folder?Symbol("\uE8B7",dim,"#F7C356"):ItemIcon(path,dim);
                var hitArea=new Grid{Width=dim+10,Height=dim+10,Background=Brush("#FFFFFF",0)};
                icon.HorizontalAlignment=HorizontalAlignment.Center;icon.VerticalAlignment=VerticalAlignment.Center;
                if(tileTone.Length>0){hitArea.Background=Brush(tileTone,dockFace=="prism"?(byte)175:(byte)255);hitArea.CornerRadius=new(6);hitArea.BorderThickness=new Thickness(1);hitArea.BorderBrush=Brush(dockFace=="ember"?"#FFD39B":dockFace=="prism"?"#FFF2EE":"#7C818C",150);}
                hitArea.Children.Add(icon);
                void ScaleIcon(bool entered){
                    try {
                        var visual=ElementCompositionPreview.GetElementVisual(icon);
                        if(!IsMotionAllowed){visual.StopAnimation("Scale");visual.Scale=System.Numerics.Vector3.One;return;}
                        visual.CenterPoint=new((float)dim/2,(float)dim/2,0);
                        var animation=visual.Compositor.CreateVector3KeyFrameAnimation();
                        var factor=entered&&model.B("zoom",true)?1.12f:1f;
                        animation.Duration=TimeSpan.FromMilliseconds(170);
                        animation.InsertKeyFrame(1,new System.Numerics.Vector3(factor,factor,1),
                            visual.Compositor.CreateCubicBezierEasingFunction(new(.2f,.7f),new(.24f,1)));
                        visual.StartAnimation("Scale",animation);
                    }catch(Exception ex){Program.Log("Dock preview motion unavailable "+ex.Message);}
                }
                hitArea.PointerEntered+=(_,_)=>ScaleIcon(true);
                hitArea.PointerExited+=(_,_)=>ScaleIcon(false);
                hitArea.PointerCanceled+=(_,_)=>ScaleIcon(false);
                if(DockLabelMode(model)!="hidden"){
                    var labelled=Stack(1);
                    labelled.Children.Add(hitArea);
                    bool web=path.StartsWith("http:",StringComparison.OrdinalIgnoreCase)||path.StartsWith("https:",StringComparison.OrdinalIgnoreCase);
                    var label=item.Folder?item.Label:web?path:(Path.GetFileNameWithoutExtension(path)??path);
                    var labelView=CenterLabel(label.Length>15?label[..15]+"…":label,10,false,dockInk);
                    if(DockLabelMode(model)=="hover"){
                        labelView.Opacity=0;hitArea.PointerEntered+=(_,_)=>labelView.Opacity=1;hitArea.PointerExited+=(_,_)=>labelView.Opacity=0;hitArea.PointerCanceled+=(_,_)=>labelView.Opacity=0;
                    }
                    labelled.Children.Add(labelView);
                    rail.Children.Add(labelled);
                } else rail.Children.Add(hitArea);
            }
        if(rail.Children.Count==0)rail.Children.Add(Txt(L("Add shortcuts in Items","أضف اختصارات من العناصر"),14,false,dockInk));
        if(model.B("replaceBar"))rail.Children.Insert(0,Symbol("\uE782",23,dockInk));
        else if(model.B("quickSearch"))rail.Children.Add(Symbol("\uE721",dim*.65,dockInk));
        if(model.B("desktopOnly",true)&&!model.B("replaceBar")&&model.S("controlStrip","off") is not "off")
        {
            var captions=model.S("controlStrip") switch {
                "system"=>new[]{"−","— %","+ ",L("Mute","كتم"),L("Settings","إعدادات"),L("Explorer","مستكشف")},
                "media"=>new[]{"⏮","⏯","⏭","−","— %","+",L("Mute","كتم")},
                "colorful"=>new[]{L("Home","رئيسية"),L("Walls","خلفيات"),L("Widgets","ويدجت"),L("Files","ملفات"),L("Stats","موارد"),L("Themes","ثيمات")},
                _=>Array.Empty<string>()};
            var colors=new[]{"#A73C52","#8453B8","#3B64A4","#17798C","#277F71","#737C28"};
            for(int k=0;k<captions.Length;k++)
                rail.Children.Add(new Border{CornerRadius=new(4),Padding=new Thickness(8,5,8,5),
                    Background=Brush(model.S("controlStrip")=="colorful"?colors[k%colors.Length]:"#333A46"),
                    Child=Txt(captions[k],12,true,"#FFFFFF"),Opacity=model.S("controlStrip")=="media"&&k<3?.45:1});
        }
        if(model.B("replaceBar")||model.B("showClock"))
            rail.Children.Add(Txt(DateTime.Now.ToString(model.B("clock12")?"hh:mm tt":"HH:mm",new CultureInfo(Ar?"ar-EG":"en-US")),17,true,dockInk));
        var color=model.B("replaceBar")?"#111825":model.S("bg","#20242E");
        var plate=new Border {Child=rail,Padding=new Thickness(17,11,17,11),CornerRadius=new(model.B("replaceBar")?0:model.B("capsule")?dim+22:Math.Clamp(model.I("radius",17),0,90)),
            Background=Brush(color,model.B("replaceBar")?(byte)255:(byte)Math.Clamp(model.I("opacity",95)*2.55,30,255)),BorderThickness=new Thickness(1),BorderBrush=Brush(border,170)};
        if(dockFace=="prism"){
            var gradient=new LinearGradientBrush{StartPoint=new Windows.Foundation.Point(0,0),EndPoint=new Windows.Foundation.Point(1,1)};
            gradient.GradientStops.Add(new GradientStop{Color=Colour(color,(byte)Math.Clamp(model.I("opacity",95)*2.55,30,255)),Offset=0});
            gradient.GradientStops.Add(new GradientStop{Color=Colour("#F6D5B5",190),Offset=.48});
            gradient.GradientStops.Add(new GradientStop{Color=Colour("#9F9CE4",210),Offset=1});
            plate.Background=gradient;plate.BorderBrush=Brush("#FFF2EE",170);
        }else if(dockFace is "keycaps" or "ember")plate.BorderBrush=Brush(dockFace=="ember"?"#FFD39B":"#7C818C");
        var side=model.B("replaceBar")?"bottom":model.S("side","bottom");
        if(side is "left" or "right")rail.Orientation=Orientation.Vertical;
        var box=new Viewbox{Child=plate,Stretch=Stretch.Uniform,MaxHeight=side is "left" or "right"?height-15:dim+(DockLabelMode(model)=="hidden"?32:50),MaxWidth=side is "left" or "right"?dim+44:double.PositiveInfinity,Margin=new Thickness(22),
            HorizontalAlignment=side=="left"?HorizontalAlignment.Left:side=="right"?HorizontalAlignment.Right:HorizontalAlignment.Center,
            VerticalAlignment=side=="bottom"?VerticalAlignment.Bottom:side=="top"?VerticalAlignment.Top:VerticalAlignment.Center};
        stage.Children.Add(box);
        return stage;
    }
    void DockView(Obj? active)
    {
        bool empty=active==null;
        var carried=dockDraftOnTabChange; dockDraftOnTabChange=null;
        var draft=carried??active?.Copy()??new Obj {{"id",Access.Id()},{"name",L("Dock","شريط التطبيقات")},{"type","dock"},{"enabled",true},
            {"side","bottom"},{"style","modern"},{"icon",44},{"spacing",12},{"radius",18},{"edge",12},{"opacity",92}};
        // New and legacy floating docks stay on the desktop by default.
        if(draft.B("desktopOnly",true))draft["replaceBar"]=false;
        if(empty)foreach(var path in LocalShortcuts())draft.A("items").Add(path);
        int index=active==null?-1:S.A("docks").IndexOf(active);
        Task CommitDock()
        {
            selectedId=draft.S("id");
            return Mutate(a=>{
                if(draft.B("desktopOnly",true))draft["replaceBar"]=false;
                if(draft.B("replaceBar")){
                    foreach(var d in a.OfType<Obj>())d.Remove("replaceBar");
                }
                if(index<0)a.Add(draft.Copy());else a[index]=draft.Copy();});
        }
        var mount=new Grid();
        var floatingOnly=new List<UIElement>();
        void FloatingOption(UIElement element) => floatingOnly.Add(element);
        var top=Stack(0);
        Toggle(top,empty?L("Enable dock with the shortcuts shown","تفعيل الشريط بالاختصارات المعروضة"):L("Enable dock","تفعيل شريط التطبيقات"),!empty&&draft.B("enabled",true),v=>Run(async()=>{
            draft["enabled"]=v;
            if(v&&S.B("hideDock"))S["hideDock"]=false;
            await CommitDock();
        }));
        var replacementOnly=Stack(6);
        top.Children.Add(Hint(L("Your shortcuts, your dock. Windows taskbar stays unchanged by default.",
            "اختصاراتك في شريطك، وشريط ويندوز يبقى كما هو افتراضيًا.")));
        ToggleSwitch? replacementToggle=null;
        var desktopToggle=Toggle(top,L("Desktop only (never above apps)","سطح المكتب فقط (لا يظهر فوق التطبيقات)"),draft.B("desktopOnly",true),v=>{
            draft["desktopOnly"]=v;
            if(v){draft["replaceBar"]=false;if(replacementToggle!=null)replacementToggle.IsOn=false;}
            if(replacementToggle!=null)replacementToggle.IsEnabled=!v;
            RenderPreview();
        });
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(desktopToggle,"Ouzen.Dock.DesktopOnly");
        replacementToggle=Toggle(top,L("Replace the main Windows taskbar (optional)","استبدال شريط مهام ويندوز الرئيسي (اختياري)"),draft.B("replaceBar"),v=>{
            draft["replaceBar"]=v&&!draft.B("desktopOnly",true);
            if(v && !draft.ContainsKey("running"))draft["running"]=true;
            RenderPreview();
        });
        replacementToggle.IsEnabled=!draft.B("desktopOnly",true);
        top.Children.Add(Hint(L("Right-click the dock to customize or remove an icon (the app stays installed). Drag a local app shortcut onto the dock to pin it. Desktop-only keeps the Windows taskbar. Turn it off to choose overlay or replacement.",
            "انقر بالزر الأيمن للتخصيص أو إزالة أيقونة دون حذف التطبيق. اسحب اختصار تطبيق محلي لتثبيته. وضع سطح المكتب فقط يبقي شريط ويندوز الأصلي؛ أوقفه لاختيار الظهور فوق التطبيقات أو الاستبدال.")));
        Bool(replacementOnly,L("Bring compatible Windows taskbar pins","إظهار اختصارات شريط ويندوز المتوافقة"),draft,"importWindowsPins",true);
        replacementOnly.Children.Add(Hint(L("Ouzen Start searches installed apps. The Windows key stays with Windows. Only the visible main bottom taskbar can be replaced; secondary taskbars, system tray and notifications are not copied. Use Restore on the bar to switch back.","قائمة أوزن تبحث في التطبيقات المثبتة. مفتاح ويندوز يضل يفتح قائمة ويندوز. الاستبدال للشريط الرئيسي الظاهر أسفل الشاشة فقط؛ أشرطة الشاشات الثانية ومنطقة الساعة والإشعارات ما بتنتقل. اضغط استعادة على الشريط للرجوع.")));
        replacementOnly.Children.Add(Hint(L("Compatible shortcut files are read when the dock loads. Some Microsoft Store, system and policy pins are not exposed by Windows; the original pins and ordering are never changed.","بيقرأ الشريط الاختصارات المتوافقة وقت التحميل. ويندوز ما بيوفّر بعض اختصارات المتجر والنظام والسياسات، وترتيب اختصاراتك الأصلية ما بيتغيّر.")));
        top.Children.Add(replacementOnly);
        items.Children.Add(Box(top,12));

        void RenderPreview()
        {
            replacementOnly.Visibility=draft.B("replaceBar")?Visibility.Visible:Visibility.Collapsed;
            foreach(var element in floatingOnly) element.Visibility=draft.B("replaceBar")?Visibility.Collapsed:Visibility.Visible;
            mount.Children.Clear();
            mount.Children.Add(DockPreview(draft,Math.Clamp(root.ActualHeight*.265,146,268)));
        }
        RenderPreview();
        items.Children.Add(mount);
        string[] ids=empty?["general","style","behavior"]:["general","style","behavior","items","more"];
        string[] names=Ar?["عام","المظهر","السلوك","العناصر","متقدمة"]:["General","Style","Behavior","Items","Advanced"];
        if(!ids.Contains(tab))tab="general";
        items.Children.Add(FilterBar(names[..ids.Length],Array.IndexOf(ids,tab),i=>{dockDraftOnTabChange=ids[i] is "items" or "more"?null:draft;tab=ids[i];Draw();}));
        if(tab=="items"&&active!=null){
            items.Children.Add(Hint(L("Add or remove shortcuts here, or drag local app shortcuts directly onto the desktop dock. Removing a pin never deletes the original.",
                "أضف الاختصارات أو أزلها هنا، أو اسحب اختصار تطبيق محلي إلى الشريط مباشرةً. إزالة الاختصار لا تحذف الملف الأصلي.")));
            DockFolders(active);Links(active,true);return;
        }
        if(tab=="more"&&active!=null){EditPanel(active,true,false);Links(active,true);return;}
        var a=Stack(13);var b=Stack(13);
        if(tab=="general")
        {
            var position=Stack(8);
            FloatingOption(position);
            a.Children.Add(position);
            position.Children.Add(Txt(L("Position","الموقع"),16,true));
            string[] sides=["bottom","top","left","right"];
            string[] labels=Ar?["أسفل","أعلى","يسار","يمين"]:["Bottom","Top","Left","Right"];
            var options=Row(6);
            var buttons=new List<Button>();
            void ChooseSide(int j)
            {
                draft["side"]=sides[j];
                for(int k=0;k<buttons.Count;k++)buttons[k].Background=Brush(k==j?accent:elevated);
                RenderPreview();
            }
            for(int k=0;k<sides.Length;k++)
            {
                int n=k;
                var button=Act(labels[n],()=>ChooseSide(n),draft.S("side","bottom")==sides[n]);
                button.Padding=new Thickness(10,6,10,6);
                buttons.Add(button);options.Children.Add(button);
            }
            position.Children.Add(Strip(options));
            RangeControl(a,L("Icon size","حجم الأيقونات"),draft,"icon",38,16,128," px",_=>RenderPreview());
            RangeControl(a,L("Icon spacing","المسافة بين الأيقونات"),draft,"spacing",14,4,48," px",_=>RenderPreview());
        }
        if(tab=="style")
        {
            FloatingOption(a); FloatingOption(b);
            a.Children.Add(Txt(L("Style","النمط"),15,true));
            var choices=new List<UIElement>();
            var captions=Ar?new[]{"حديث","ماك","بسيط","عائم","شفاف","زجاجي","مضغوط","مستدير","كلاسيكي","بلا حدود","مفاتيح فحمية","جمر برتقالي","زجاج طيفي"}:DockStyles.Take(10).Concat(new[]{"Charcoal keys","Orange ember","Prism glass"}).ToArray();
            void StylesList()
            {
                choices.Clear();
                for(int i=0;i<DockStyles.Length;i++)
                {
                    int n=i;
                    var sample=Stack(7);
                    var dots=Row(5);
                    dots.HorizontalAlignment=HorizontalAlignment.Center;
                    foreach(string c in new[]{"#2D89F5","#FFC562","#42CAAC","#D674F8"})
                        dots.Children.Add(new Border{Width=11,Height=11,CornerRadius=new(n==7?6:3),Background=Brush(c)});
                    sample.Children.Add(new Border {Background=Brush(Swatches[n],n==4?(byte)70:(byte)235),Child=dots,Padding=new Thickness(8),CornerRadius=new(n==8?2:12)});
                    sample.Children.Add(CenterLabel(captions[n],12));
                    choices.Add(Tile(captions[n],sample,()=>{
                        draft["style"]=DockStyles[n];draft["bg"]=Swatches[n];
                        draft["border"]=n is 1 or 5 or 10 or 11 or 12;draft["shadow"]=n is 1 or 3 or 10 or 11;
                        if(n>=10)draft["fg"]=n==12?"#22243A":"#F4F5F7";
                        draft["radius"]=n switch{7=>42,8=>2,1=>23,_=>14};
                        StylesList();RenderPreview();
                    },draft.S("style","modern")==DockStyles[n],7));
                }
                if(a.Children.Count>1)a.Children.RemoveAt(1);
                a.Children.Add(Across(choices,WidthAvailable>1000?3:2));
            }
            StylesList();
            RangeControl(b,L("Opacity","نسبة الظهور"),draft,"opacity",98,12,100,"%",_=>RenderPreview());
            ColorChoices(b,L("Background","الخلفية"),draft,"bg","#20242E");
            var stripModes=new[]{"off","system","media","colorful"};
            Select(b,L("Control strip (desktop-only)","شريط تحكم (لسطح المكتب فقط)"),Ar?new[]{"بلا شريط","النظام والصوت","الوسائط والصوت","اختصارات ملونة"}:
                new[]{"None","System and sound","Media and sound","Colorful shortcuts"},Math.Max(0,Array.IndexOf(stripModes,draft.S("controlStrip","off"))),
                n=>{draft["controlStrip"]=stripModes[n];RenderPreview();});
            b.Children.Add(Hint(L("Choose a strip, then Apply. Audio uses the current Windows output; media transport is unavailable without verified session support. Existing app shortcuts stay on the dock. The strip only appears in desktop-only mode.","اختر شريط التحكم ثم طبّق. الصوت يستخدم مخرج ويندوز الحالي؛ أزرار التنقل في الوسائط غير متاحة دون دعم جلسة وسائط موثّق. تبقى اختصاراتك محفوظة، ويظهر شريط التحكم فقط في وضع سطح المكتب.")));
            FloatingOption(Toggle(b,L("Floating capsule","كبسولة عائمة"),draft.B("capsule"),v=>{draft["capsule"]=v;RenderPreview();}));
        }
        if(tab=="behavior")
        {
            var floating=Stack(8);
            FloatingOption(floating); a.Children.Add(floating);
            RangeControl(floating,L("Distance from edge","البعد عن الحافة"),draft,"edge",10,0,300," px");
            Choice(floating,L("Display","الشاشة"),draft,"screen",DisplayKeys(false),DisplayNames(false));
            floating.Children.Add(Hint(L("Each dock stores its own size, theme, labels and location per display. Copy it to another display and customize independently.","يحفظ كل شريط حجمه وألوانه وأسماءه وموقعه بشكل مستقل لكل شاشة. انسخه إلى شاشة أخرى ثم خصّصه بحرية.")));
            if(active!=null)floating.Children.Add(Btn(L("Copy dock to another display","نسخ الشريط إلى شاشة أخرى"),()=>CloneDockDisplay(draft)));
            Bool(a,L("Running apps","التطبيقات المفتوحة"),draft,"running");
            Bool(a,L("Group windows by app","تجميع النوافذ حسب التطبيق"),draft,"groupRunning",true);
            a.Children.Add(Hint(L("Favorites stay in their saved order. A grouped icon shows the window count and opens a list of real running windows. Right-click an unpinned running app to add it to Ouzen favorites; Windows pins remain unchanged.", "تبقى المفضلة بترتيبها المحفوظ. يظهر عدد النوافذ على الأيقونة المجمعة، وتفتح قائمة النوافذ الحقيقية. انقر بالزر الأيمن على تطبيق مفتوح غير مثبت لإضافته إلى مفضلة أوزن دون تغيير اختصارات ويندوز.")));
        }
        if(tab!="style")
        {
            b.Children.Add(Txt(L("Behavior","السلوك"),16,true));
            var floating=Stack(8);
            FloatingOption(floating); b.Children.Add(floating);
            Bool(floating,L("Auto-hide","إخفاء تلقائي"),draft,"autohide");
            if(tab=="behavior")AdaptiveDockOptions(floating,draft);
            Toggle(b,L("Smooth icon magnification on hover","تكبير وتصغير الأيقونات بسلاسة عند المرور"),draft.B("zoom",true),v=>{draft["zoom"]=v;RenderPreview();});
            b.Children.Add(Hint(L("Animation follows your performance and reduced-motion preferences. Hover over the preview icons to try it.",
                "الحركة تتبع إعدادات الأداء وتقليل الحركة. مرّر المؤشر فوق أيقونات المعاينة لتجربتها.")));
            Bool(b,L("Running indicators","مؤشرات التطبيقات المفتوحة"),draft,"indicator",true);
            var clockPanel=Stack(0);b.Children.Add(clockPanel);FloatingOption(clockPanel);
            Toggle(clockPanel,L("Show dock clock","إظهار ساعة الشريط"),draft.B("showClock"),v=>{draft["showClock"]=v;RenderPreview();});
            Toggle(b,L("12-hour clock","الساعة بنظام ١٢ ساعة"),draft.B("clock12"),v=>{draft["clock12"]=v;RenderPreview();});
            var labels=new[]{"always","hover","hidden"};
            Select(b,L("Application names","أسماء التطبيقات"),Ar?new[]{"دائماً","عند المرور","مخفية"}:new[]{"Always","On hover","Hidden"},Array.IndexOf(labels,DockLabelMode(draft)),n=>{draft["labelMode"]=labels[n];draft["labels"]=labels[n]=="always";RenderPreview();});
            Bool(b,L("Separate pins from running apps","فصل المثبتة عن التطبيقات المفتوحة"),draft,"separateRunning",true);
            Bool(b,L("Drag favorites to reorder","اسحب المفضلة لتغيير ترتيبها"),draft,"reorderDrag",true);
            Bool(b,L("Preview open windows on hover","معاينة النوافذ المفتوحة عند المرور"),draft,"windowPreview");
            Bool(b,L("Allow safe live window thumbnail","السماح بمعاينة مصغرة آمنة للنوافذ"),draft,"thumbnailPreview");
            b.Children.Add(Hint(L("Window previews are local and exclude protected, elevated or unverified windows. Live thumbnails are optional.","المعاينة محلية، وتستثني النوافذ المحمية أو المرتفعة الصلاحيات أو غير الموثقة. المعاينة الحية اختيارية.")));
            FloatingOption(Toggle(b,L("Show dock search button","إظهار زر البحث في الشريط"),draft.B("quickSearch"),v=>draft["quickSearch"]=v));
            Bool(b,L("Show reported download progress","عرض تقدّم التنزيل المبلّغ عنه"),draft,"showProgress");
            b.Children.Add(Hint(L("Only apps that explicitly publish compatible download progress can show it. Unsupported apps have no guessed progress.","فقط التطبيقات التي ترسل تقدّم تنزيل متوافق تعرضه. لا يتم تخمين تقدّم التطبيقات غير المدعومة.")));
        }
        items.Children.Add(Across(new[]{Box(a,18),Box(b,18)},WidthAvailable>730?2:1,14));
        RenderPreview();
        items.Children.Add(Btn(empty?L("Create dock","إنشاء الشريط"):L("Apply changes","تطبيق التغييرات"),CommitDock,true,"\uE73E"));
    }
}
