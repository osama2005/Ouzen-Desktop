using Windows.Storage.FileProperties;
using Windows.Graphics.Imaging;
namespace Ouzen;

internal sealed partial class MainWindow
{
    static readonly string[] Extensions = [".jpeg", ".jpg", ".bmp", ".webp", ".png", ".mp4", ".webm", ".mkv"];
    bool wallDetail;
    int offset;
    string wallKey = "*";
    Obj wallOptions = new();
    string optionsId = "";
    string TypeName(string t) => t == "video" ? L("Video", "فيديو") : L("Static", "ثابتة");
    static string QualityLabel(Wall w) => w.Resolution switch {
        "3840 × 2160" => "4K", "1920 × 1080" => "1080p", "1280 × 720" => "720p",
        _ => w.Resolution
    };
    async Task<Wall> ReadWall(string path)
    {
        if (path.StartsWith(@"\\") || Wall.Kind(path) == "")
            throw new InvalidDataException(L("Select a supported local file.", "اختر ملف وسائط محليًا مدعومًا."));
        var file = await StorageFile.GetFileFromPathAsync(path);
        string type = Wall.Kind(path);
        uint w = 0, h = 0;
        string cover = "";
        try
        {
            if (type == "video")
            {
                var props = await file.Properties.GetVideoPropertiesAsync();
                w = props.Width;
                h = props.Height;
            }
            else
            {
                var props = await file.Properties.GetImagePropertiesAsync();
                w = props.Width;
                h = props.Height;
            }
            using var thumb = await file.GetThumbnailAsync(type == "video" ? ThumbnailMode.VideosView : ThumbnailMode.PicturesView, 520, ThumbnailOptions.UseCurrentScale);
            if (thumb != null && thumb.Type == ThumbnailType.Image)
            {
                Directory.CreateDirectory(Library.Cache);
                if(thumb.Size<=(ulong)ThumbnailCachePolicy.MaxItemBytes&&ThumbnailCachePolicy.SafeDirectory(Library.Cache)){
                    string generated=Path.Combine(Library.Cache,Access.Id()+".jpg");
                    bool created=false;
                    try{
                        await using(var f=new FileStream(generated,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                            created=true;
                            using var input=thumb.AsStreamForRead();
                            byte[] buffer=new byte[65536];long bytes=0;
                            int n;while((n=await input.ReadAsync(buffer))!=0){
                                bytes+=n;if(bytes>ThumbnailCachePolicy.MaxItemBytes)throw new IOException("Thumbnail too large");
                                await f.WriteAsync(buffer.AsMemory(0,n));
                            }
                        }
                        cover=generated;
                    }catch{if(created)try{File.Delete(generated);}catch{}throw;}
                }
            }
        }
        catch (Exception e) when (e is IOException or COMException or ArgumentException) { cover = ""; }
        if (cover == "" && type != "video")
            cover = path;
        return new(path, Path.GetFileNameWithoutExtension(path), type, w > 0 && h > 0 ? $"{w} × {h}" : "", cover, false, 0, "");
    }
    async Task AddFiles(IEnumerable<string> incoming, bool show = true, bool rebuild = false)
    {
        int skipped = 0, added = 0;
        var existing = new HashSet<string>(vm.Walls.Select(w => w.Path), StringComparer.OrdinalIgnoreCase);
        Wall? first = null;
        foreach (var path in incoming.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (closed)
                return;
            if (!rebuild && existing.Contains(path))
                continue;
            try
            {
                var wall = await ReadWall(path);
                if (closed)
                    return;
                db.Add(wall);
                if(added==0||IsGeneratedWallpaperCover(wall.Cover))TrimWallpaperThumbnails();
                first ??= wall;
                added++;
            }
            catch (Exception e) when (e is not OutOfMemoryException) { skipped++; }
            if (added % 15 == 0)
                await Task.Yield();
        }
        if (show && !closed)
        {
            vm.Selected = first ?? vm.Selected;
            vm.Query = "";
            search.Text = "";
            gallery = false;
            wallDetail = false;
            vm.Filter = "all";
            offset = 0;
            vm.Page = "walls";
            Draw();
            Warn(L($"Added {added} · Skipped {skipped}. Originals kept in place.", $"تمت إضافة {added} وتخطي {skipped}. الملفات الأصلية بقيت في مواقعها."), skipped == 0);
        }
    }
    void TrimWallpaperThumbnails()
    {
        // Evict only generated cache files in the private, non-reparse cache.
        // Native wallpaper assignments always reference original media (or their
        // separately managed still-picture conversion), never these thumbnails.
        if(!ThumbnailCachePolicy.SafeDirectory(Library.Cache))return;
        try{
            foreach(var f in ThumbnailCachePolicy.Evictions(new DirectoryInfo(Library.Cache).EnumerateFiles("*.jpg"))){
                db.ForgetThumbnail(f.FullName);
                try{f.Delete();}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }catch(IOException e){Program.Log("Thumbnail trim unavailable: "+e.Message);}
        catch(UnauthorizedAccessException e){Program.Log("Thumbnail trim unavailable: "+e.Message);}
    }
    async Task ImportFolder()
    {
        var dir = await Folder();
        if (dir == null)
            return;
        await AddFiles(await Task.Run(() => Scan(dir.Path)));
    }
    static string[] Scan(string dir) => Directory.EnumerateFiles(dir, "*", new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true, AttributesToSkip = System.IO.FileAttributes.ReparsePoint | System.IO.FileAttributes.System | System.IO.FileAttributes.Hidden }).Where(x => Wall.Kind(x) != "").ToArray();
    async Task OnDrop(IReadOnlyList<IStorageItem> files)
    {
        if (vm.Page == "dock")
        {
            await AddNexusDroppedItems(files.Select(f => f.Path));
            return;
        }
        List<string> paths = [];
        foreach (var f in files)
            if (f.IsOfType(StorageItemTypes.Folder))
                paths.AddRange(await Task.Run(() => Scan(f.Path)));
            else
                paths.Add(f.Path);
        await AddFiles(paths);
    }
    void FilterWalls(string id)
    {
        vm.Filter = id;
        offset = 0;
        scroll.ChangeView(null, 0, null, true);
        Draw();
    }
    MenuFlyout DisplayMenu()
    {
        var menu = new MenuFlyout();
        foreach (var (key, label) in DisplayKeys(true).Zip(DisplayNames(true)))
        {
            var option = new ToggleMenuFlyoutItem { Text = label, IsChecked = wallKey == key };
            option.Click += (_, _) => { wallKey = key; Draw(); };
            menu.Items.Add(option);
        }
        return menu;
    }
    MenuFlyout ViewMenu()
    {
        var menu = new MenuFlyout();
        foreach (var (id,name) in new[] {("recent",L("Recent","الأحدث")), ("az","A → Z"), ("za","Z → A"), ("type",L("File type","نوع الملف"))})
        {
            var option = new ToggleMenuFlyoutItem { Text=name, IsChecked=vm.Sort == id };
            option.Click += (_, _) => { vm.Sort = id; FilterWalls(vm.Filter); };
            menu.Items.Add(option);
        }
        menu.Items.Add(new MenuFlyoutSeparator());
        var fav = new ToggleMenuFlyoutItem { Text=L("Favorites only","المفضلة فقط"), IsChecked=vm.Filter=="favorites" };
        fav.Click += (_,_) => FilterWalls(vm.Filter=="favorites" ? "all" : "favorites");
        menu.Items.Add(fav);
        var list = new ToggleMenuFlyoutItem { Text=L("List view","عرض كقائمة"), IsChecked=vm.ListMode };
        list.Click += (_,_) => { vm.ListMode = !vm.ListMode; FilterWalls(vm.Filter); };
        menu.Items.Add(list);
        var show = new MenuFlyoutItem { Text = L("Edit slideshow", "تعديل عرض الشرائح") };
        show.Click += (_,_) => Run(Slideshow);
        menu.Items.Add(show);
        var schedule=new MenuFlyoutItem{Text=L("Day / night wallpaper schedule","جدولة خلفية النهار والليل")};
        schedule.Click+=(_,_)=>Run(EditAppearanceSchedule);menu.Items.Add(schedule);
        var collections=new MenuFlyoutItem{Text=L("Favorite wallpaper collections","مجموعات الخلفيات المفضلة")};
        collections.Click+=(_,_)=>Run(FavoriteWallpaperCollections);menu.Items.Add(collections);
        return menu;
    }
    Grid SplitAction(Button main, Button drop, bool apply = false)
    {
        string fill = apply ? WorkspacePrimaryFill : WorkspaceAccent;
        foreach (var b in new[]{main,drop})
        {
            b.Height = apply ? 43 : 40;
            b.Background = Brush(fill);
            b.BorderThickness = new Thickness(0);
            b.Foreground = Brush(OnFill(fill));
        }
        main.HorizontalAlignment = HorizontalAlignment.Stretch;
        main.Padding = new Thickness(10,1,8,1);
        main.CornerRadius = new CornerRadius(8,0,0,8);
        drop.CornerRadius = new CornerRadius(0,8,8,0);
        drop.Width = apply ? 40 : 31;
        drop.Padding = new Thickness(1);
        drop.Content = Glyph("\uE70D",12);
        if(drop.Content is FontIcon dropGlyph)dropGlyph.Foreground=Brush(OnFill(fill));
        if (apply)
        {
            main.BorderBrush = drop.BorderBrush = Brush(fill);
            main.BorderThickness = new Thickness(1);
            drop.BorderThickness = new Thickness(0,1,1,1);
        }
        return Pair(main, drop, 0);
    }
    Button FlyoutButton(string glyph, string label, MenuFlyout menu)
    {
        var b = MakeButton(label,false,null);
        b.Content = Glyph(glyph,17);
        b.Padding = new Thickness(6,0,6,0);
        b.Height = 39;
        b.Width = root.ActualWidth < 1350 ? 38 : 45;
        b.Flyout = menu;
        Tip(b,label);
        return b;
    }
    IEnumerable<Wall> GalleryItems() => vm.Walls.Where(w=>w.Star);
    void WallPage()
    {
        var list = vm.Filtered(gallery ? GalleryItems() : null).ToList();
        if (wallDetail && vm.Selected is Wall selectedWall && list.Any(x=>x.Path==selectedWall.Path))
        {
            selectedWall=list.First(x=>x.Path==selectedWall.Path);
            var head=Row(13);
            head.Children.Add(IconBtn("\uE72B",L("Back to library","العودة إلى المكتبة"),()=>{wallDetail=false;JumpTop();}));
            head.Children.Add(Txt(L("Wallpaper details","تفاصيل الخلفية"),22,true));
            heading.Children.Add(head);
            Inspector(selectedWall);
            double h=Math.Clamp(WidthAvailable*.56,185,Math.Max(245,root.ActualHeight-375));
            items.Children.Add(Tile(L("Preview","معاينة"),WallpaperPreview(selectedWall,h,detail:true),()=>Run(()=>Preview(selectedWall)),false,0));
            var info=Stack(4);
            info.Children.Add(Txt(selectedWall.Name,20,true,fg,true));
            var detailMeta=TypeName(selectedWall.Type)+(selectedWall.Resolution.Length>0?" · "+selectedWall.Resolution:"");
            info.Children.Add(Hint(detailMeta));
            if(!File.Exists(selectedWall.Path))info.Children.Add(Hint(L("Source file is missing. Choose a different wallpaper.","الملف الأصلي غير موجود. اختر خلفية أخرى.")));
            var detailRow=Pair(info,FlyoutButton("\uE712",L("Options","خيارات"),WallMenu(selectedWall)));
            detailRow.FlowDirection=Reading;items.Children.Add(Box(detailRow,14));
            if(selectedWall.Type=="video")RangeControl(items,L("Volume","مستوى الصوت"),wallOptions,"volume",30,0,100,"%");
            var others=list.Where(w=>w.Path!=selectedWall.Path).Take(4).ToArray();
            if(others.Length>0){
                items.Children.Add(Txt(L("Other wallpapers","خلفيات أخرى"),15,true,fg,true));
                items.Children.Add(Across(others.Select(w=>Tile(w.Name,WallpaperPreview(w,83),()=>{vm.Selected=w;Draw();},false,0)),
                    SectionColumns(WidthAvailable,135,4),10));
            }
            return;
        }
        wallDetail=false;
        if (vm.Filter is "live" or "gif") vm.Filter = "all";
        // Anticipate the inspector before its visibility is set by selection.
        // This also works with horizontal navigation (RailWidth is then zero).
        double width = Math.Max(200,root.ActualWidth-RailWidth-(list.Count>0?PanelWidth+13:0)-ContentInset*2-36) / zoom;
        bool full = width >= 790;
        bool compact = width < 617;
        var filters = Row(full ? 12 : 5);
        foreach (var (id, name, icon) in new[] { ("all", L("All", "الكل"), "\uECA5"), ("image", L("Static", "ثابتة"), "\uEB9F"), ("video", L("Video", "فيديو"), "\uE714") })
        {
            bool chosen = id == vm.Filter;
            var b = Act(name, () => FilterWalls(id), chosen);
            b.Height = 38;
            b.Padding = new Thickness(full ? 14 : compact ? 8 : 7, 1, full ? 14 : compact ? 8 : 7, 1);
            var label = Row(full ? 8 : 6);
            label.FlowDirection=Reading;
            string ink=chosen?OnFill(WorkspacePrimaryFill):fg;
            if (icon != "")
            {
                var filterIcon=Glyph(icon,15);filterIcon.Foreground=Brush(ink);
                label.Children.Add(filterIcon);
            }
            // Always keep readable labels; the strip can scroll at narrow widths.
            label.Children.Add(Txt(name, 13, chosen,ink));
            b.Content = label;
            b.CornerRadius=new(WorkspaceButtonRadius);
            if (!chosen) b.Background = Brush(elevated);
            Tip(b,name);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(b,chosen?L("Selected","محدد"):"");
            filters.Children.Add(b);
        }
        var addText = L("Add Wallpaper","إضافة خلفية");
        var add = Btn(addText, async () => await AddFiles((await Pick(true, Extensions)).Select(x => x.Path)), true, "\uE710");
        if (width<340) {
            var plus=Glyph("\uE710",16);plus.Foreground=Brush(OnFill(WorkspacePrimaryFill));add.Content=plus;
        }
        Tip(add,addText);
        var import = new MenuFlyout();
        var folder = new MenuFlyoutItem { Text=L("Import folder","استيراد مجلد") };
        folder.Click += (_,_) => Run(ImportFolder);
        import.Items.Add(folder);
        var actions = Row(full ? 12 : 6);
        actions.Children.Add(SplitAction(add,FlyoutButton("\uE70D",folder.Text,import)));
        actions.Children.Add(FlyoutButton("\uE7F4", L("Choose display","اختيار الشاشة"),DisplayMenu()));
        actions.Children.Add(FlyoutButton("\uE8CB", L("Sort, favorites and view","الترتيب والمفضلة والعرض"),ViewMenu()));
        var filterStrip=Strip(filters);filterStrip.FlowDirection=Reading;
        // On compact windows give the filter and action strips separate rows,
        // avoiding cropped controls and keeping all navigation reachable.
        if (width < 890 || compact)
        {
            heading.Children.Add(filterStrip);
            var actionStrip=Strip(actions);actionStrip.FlowDirection=Reading;
            heading.Children.Add(actionStrip);
        }
        else heading.Children.Add(Pair(filterStrip, actions, 6));
        var count=Hint(L($"{list.Count} shown · {vm.Walls.Count} in library",$"{list.Count} معروضة · {vm.Walls.Count} في المكتبة"));
        count.Margin=new(2,2,2,1);
        heading.Children.Add(count);
        if (vm.Filter=="favorites")
            heading.Children.Add(Act(L("Favorites only  ×","المفضلة فقط  ×"), () => FilterWalls("all"),true,"\uE735"));
        if (list.Count == 0)
        {
            bool filtered=vm.Walls.Count>0 && (gallery || vm.Filter!="all" || !string.IsNullOrWhiteSpace(vm.Query));
            var empty=Stack(12);empty.Margin=new Thickness(8,28,8,28);
            empty.Children.Add(SectionIcon(gallery?"\uEB51":"\uEB9F",72));
            var title=Txt(gallery?L("No matching favorites","لا توجد مفضلات مطابقة"):
                vm.Walls.Count==0?L("Your wallpapers","خلفياتك"):L("No matches","لا توجد نتائج"),23,true,fg,true);
            title.TextAlignment=TextAlignment.Center;empty.Children.Add(title);
            var explanation=Hint(gallery?L("Mark a wallpaper with a star from the library.","أضف نجمة لإحدى خلفياتك من المكتبة."):
                filtered?L("Try a different search or show all wallpapers.","جرّب بحثًا آخر أو اعرض كل الخلفيات."):
                L("Drop a photo or video here. Originals remain in their folders.","اسحب صورة أو فيديو إلى هنا. تبقى الملفات الأصلية في مجلداتها."));
            explanation.TextAlignment=TextAlignment.Center;empty.Children.Add(explanation);
            var pick=Btn(L("Choose files","اختيار ملفات"),async()=>await AddFiles((await Pick(true,Extensions)).Select(x=>x.Path)),true,"\uE8E5");
            pick.HorizontalAlignment=HorizontalAlignment.Center;
            empty.Children.Add(pick);
            if(filtered){
                var show=Act(L("Show all wallpapers","عرض كل الخلفيات"),()=>{
                    gallery=false;vm.Query="";search.Text="";FilterWalls("all");
                });
                show.HorizontalAlignment=HorizontalAlignment.Center;empty.Children.Add(show);
            }
            items.Children.Add(Box(empty,20));
            return;
        }
        vm.Selected = list.FirstOrDefault(w => w.Path == vm.Selected?.Path) ?? list[0];
        Inspector(vm.Selected);
        int cols = vm.ListMode ? 1 : SectionColumns(WidthAvailable,170,3,10);
        int batch = cols * (vm.ListMode ? 14 : 6);
        if (offset >= list.Count)
            offset = 0;
        int current = list.IndexOf(vm.Selected);
        if (current < offset || current >= offset + batch)
            offset = current / batch * batch;
        double cellWidth = (WidthAvailable - (cols-1)*10) / cols;
        double height = Math.Clamp(Math.Min(cellWidth * .69, (root.ActualHeight - (root.ActualWidth < 1350 ? 212 : 262)) / 3), 148, 282);
        items.Children.Add(Across(list.Skip(offset).Take(batch).Select(w => Card(w, height)), cols));
        if (list.Count > batch)
        {
            var pager = Row();
            void Move(int n)
            {
                offset = n;
                vm.Selected = list[n];
                scroll.ChangeView(null, 0, null, true);
                Draw();
            }
            if (offset > 0)
                pager.Children.Add(Act(L("Previous", "السابق"), () => Move(Math.Max(0, offset - batch))));
            pager.Children.Add(Txt($"{offset + 1} – {Math.Min(offset + batch, list.Count)} / {list.Count}"));
            if (offset + batch < list.Count)
                pager.Children.Add(Act(L("Next", "التالي"), () => Move(offset + batch)));
            items.Children.Add(pager);
        }
    }
    static bool IsGeneratedWallpaperCover(string path) =>
        !string.IsNullOrEmpty(path)&&ThumbnailCachePolicy.GeneratedName(Path.GetFileName(path))&&
        string.Equals(Path.GetDirectoryName(path),Library.Cache,StringComparison.OrdinalIgnoreCase);
    // Keep the displayed size separate from the decode request. Generated
    // 520px thumbnails never need extra-large decodes; the existing shared
    // bounded bitmap cache can therefore reuse the same source at each size.
    // A missing/evicted still thumbnail uses the original file at a bounded
    // decode width. Video thumbnails never open a video as an image.
    FrameworkElement WallpaperPreview(Wall w,double height,double width=double.NaN,bool detail=false)
    {
        string cover=File.Exists(w.Cover)?w.Cover:w.Type=="video"?"":w.Path;
        bool generated=IsGeneratedWallpaperCover(cover);
        double decodeWidth=WallpaperPreviewBudget.RequestWidth(generated,height,width,detail);
        var picture=Picture(cover,height,decodeWidth);
        picture.Width=width;
        picture.Stretch=Stretch.UniformToFill;
        var view=new Grid{Height=height,Width=width,Background=Brush(elevated),CornerRadius=new(WorkspaceTileRadius)};
        view.Children.Add(new Border{Child=Symbol(w.Type=="image"?"\uEB9F":"\uE714",27),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
        if(picture.Source!=null)view.Children.Add(picture);
        return view;
    }
    FrameworkElement Card(Wall w, double h)
    {
        bool selected = w.Path == vm.Selected?.Path;
        bool active = S.O("walls").Any(k => k.Value is Obj obj && obj.S("source", obj.S("path")) == w.Path);
        // Treat the image and its title as distinct areas. The footer always
        // uses the interface palette instead of text over an opaque gradient.
        // Keep the same selection, details, context menu and automation names.
        double footer=Math.Max(57,Math.Ceiling(50*zoom));
        double height=vm.ListMode?Math.Max(82,footer+16):Math.Max(h,footer+90);
        double cardRadius=Math.Max(18,WorkspaceTileRadius);
        var frame=new Grid{CornerRadius=new(cardRadius),Height=height,Background=WorkspaceSurfaceBrush()};
        var bg=new Grid{CornerRadius=new(cardRadius)};
        double thumbWidth=vm.ListMode?Math.Clamp(WidthAvailable*.26,76,135):double.NaN;
        double photoHeight=vm.ListMode?height:height-footer;
        var cover=WallpaperPreview(w,photoHeight,thumbWidth);
        cover.HorizontalAlignment=vm.ListMode?(Ar?HorizontalAlignment.Right:HorizontalAlignment.Left):HorizontalAlignment.Stretch;
        cover.VerticalAlignment=VerticalAlignment.Top;
        bg.Children.Add(cover);
        var text=Stack(3);text.FlowDirection=Reading;
        text.Children.Add(Txt(w.Name,15,true,fg));
        var meta=Row(6);
        if(w.Star)meta.Children.Add(Glyph("\uE735",12));
        meta.Children.Add(Glyph(w.Type=="image"?"\uEB9F":"\uE714",13));
        foreach(var g in meta.Children.OfType<FontIcon>())g.Foreground=Brush(muted);
        string quality=QualityLabel(w);
        meta.Children.Add(Txt(TypeName(w.Type)+(quality.Length==0?"":" · \u2066"+quality+"\u2069"),12,false,muted));
        text.Children.Add(meta);
        bg.Children.Add(new Border{Child=text,VerticalAlignment=vm.ListMode?VerticalAlignment.Center:VerticalAlignment.Bottom,
            Height=vm.ListMode?double.NaN:footer,
            CornerRadius=vm.ListMode?new(0):new(0,0,cardRadius,cardRadius),
            BorderThickness=vm.ListMode?new(0):new(0,1,0,0),
            BorderBrush=Brush(border,130),
            Padding=vm.ListMode?(Ar?new Thickness(42,8,thumbWidth+12,8):new Thickness(thumbWidth+12,8,42,8)):
                (Ar?new Thickness(42,6,12,6):new Thickness(12,6,42,6)),
            Background=vm.ListMode?Brush("#000000",0):Brush(surface,light?(byte)236:(byte)214)});
        if(selected)
        {
            var check=Glyph("\uE73E",14);check.Foreground=Brush(OnFill(WorkspacePrimaryFill));
            bg.Children.Add(new Border{Background=Brush(WorkspacePrimaryFill),CornerRadius=new(14),Child=check,Width=27,Height=27,
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(9)});
        }
        if(active)
        {
            var on=Glyph("\uE7F4",14);on.Foreground=Brush("#FFFFFF");
            bg.Children.Add(new Border{Background=Brush("#197A52"),CornerRadius=new(14),Child=on,Width=27,Height=27,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(9)});
        }
        frame.Children.Add(bg);
        var select=Act("",()=>{
            if(vm.Page=="home"){vm.Selected=w;gallery=false;vm.Filter="all";vm.Navigate("walls");}
            else if(!selected){vm.Selected=w;Draw();}
            else{wallDetail=true;JumpTop();}
        });
        select.HorizontalAlignment=HorizontalAlignment.Stretch;
        select.VerticalAlignment=VerticalAlignment.Stretch;
        select.Background=Brush("#000000",0);
        select.CornerRadius=new(WorkspaceTileRadius);
        select.BorderBrush=Brush(selected?WorkspacePrimaryFill:border);
        select.BorderThickness=new Thickness(selected?2:1);
        select.ContextFlyout=WallMenu(w);
        Tip(select,w.Name+(active?L(" · In use"," · قيد الاستخدام"):""));
        frame.Children.Add(select);
        var menu=MakeButton("",false,null);
        var menuIcon=Glyph("\uE712",16);menuIcon.Foreground=Brush(fg);
        menu.Content=menuIcon;
        menu.Foreground=Brush(fg);
        menu.Background=Brush("#000000",0);
        menu.BorderThickness=new Thickness(0);
        menu.Padding=new Thickness(6);
        menu.HorizontalAlignment=Ar?HorizontalAlignment.Left:HorizontalAlignment.Right;
        menu.VerticalAlignment=VerticalAlignment.Bottom;
        menu.Margin=Ar?new Thickness(7,0,0,10):new Thickness(0,0,7,10);
        Tip(menu,L("Wallpaper options","خيارات الخلفية"));
        menu.Flyout=WallMenu(w);
        frame.Children.Add(menu);
        return frame;
    }
    MenuFlyout WallMenu(Wall w)
    {
        var menu = new MenuFlyout();
        void ActionItem(string label, Func<Task> act)
        {
            var mi = new MenuFlyoutItem { Text = label };
            mi.Click += (_, _) => Run(act);
            menu.Items.Add(mi);
        }
        ActionItem(L("Wallpaper details","تفاصيل الخلفية"),()=>{vm.Selected=w;wallDetail=true;JumpTop();return Task.CompletedTask;});
        ActionItem(L("Preview","معاينة"), () => Preview(w));
        if (gallery && !vm.Walls.Any(item => item.Path == w.Path))
        {
            ActionItem(L("Add to library","إضافة إلى المكتبة"), () => {
                db.Add(w);
                gallery=false;
                vm.Selected=w;
                FilterWalls("all");
                return Task.CompletedTask;
            });
            return menu;
        }
        ActionItem(w.Star ? L("Remove favorite", "إزالة من المفضلة") : L("Add favorite", "إضافة للمفضلة"), () => { db.Exec("UPDATE media SET star=1-star WHERE path=$p0", w.Path); Draw(); return Task.CompletedTask; });
        ActionItem(L("Rename / category", "تغيير الاسم والفئة"), async () =>
        {
            var p = Stack();
            var n = Field(p, L("Name", "الاسم"), w.Name);
            var c = Field(p, L("Category", "الفئة"), w.Category);
            if (await Dialog(L("Wallpaper details", "بيانات الخلفية"), p, L("Save", "حفظ")) && n.Text.Trim().Length > 0)
            {
                db.Exec("UPDATE media SET name=$p0,category=$p1 WHERE path=$p2", n.Text.Trim(), c.Text.Trim(), w.Path);
                Draw();
            }
        });
        ActionItem(L("Add to slideshow", "إضافة لعرض الشرائح"), async () => { var arr = S.A("playlist"); if (!arr.Any(v => v?.ToString() == w.Path)) arr.Add(w.Path); await Save(); });
        ActionItem(L("Open containing folder", "فتح موقع الملف"), () => { Open(Path.GetDirectoryName(w.Path)!); return Task.CompletedTask; });
        ActionItem(L("Remove from library", "إزالة من المكتبة"), async () =>
        {
            if (await Confirm(L("Remove this item from the library and slideshow? The original file stays on disk.", "إزالة العنصر من المكتبة وعرض الشرائح مع الاحتفاظ بالملف الأصلي؟")))
            {
                var arr = S.A("playlist");
                for (int i = arr.Count - 1; i >= 0; i--)
                    if (arr[i]?.ToString() == w.Path)
                        arr.RemoveAt(i);
                await Save(null, false);
                db.Exec("DELETE FROM media WHERE path=$p0", w.Path);
                vm.Selected = null;
                Draw();
            }
        });
        return menu;
    }
    string[] DisplayNames(bool all) => vm.Displays.OfType<Obj>().Select((x, i) => $"{i + 1}   ·   {x.I("width")} × {x.I("height")}" + (x.B("primary") ? L("   Main", "   الأساسية") : "")).Prepend(all ? L("All displays", "كل الشاشات") : L("Primary display", "الشاشة الأساسية")).ToArray();
    string[] DisplayKeys(bool all) => vm.Displays.OfType<Obj>().Select(x => x.S("id")).Prepend(all ? "*" : "").ToArray();
    void InlineChoice(StackPanel p, string label, string[] names, int current, Action<int> changed)
    {
        var c = new ComboBox { ItemsSource = names, SelectedIndex = Math.Max(0,current), Width = Math.Round((PanelWidth-40)*.51),
            CornerRadius = new CornerRadius(6), Background = Brush(elevated), MinHeight=34 };
        Tip(c,label);
        c.SelectionChanged += (_,_) => { if (!rendering && c.SelectedIndex >= 0) changed(c.SelectedIndex); };
        p.Children.Add(Pair(Txt(label, 13, false, null, true), c, 4));
    }
    async Task ChangeInterval(int minutes)
    {
        if (minutes < 0) { await Slideshow(); Draw(); return; }
        var next = S.Copy();
        next["interval"] = minutes;
        if (minutes != 0 && next.A("playlist").Count == 0)
        {
            foreach (var wall in vm.Walls.Where(item => File.Exists(item.Path)))
                next.A("playlist").Add(wall.Path);
            if (next.A("playlist").Count == 0) { await Slideshow(); Draw(); return; }
        }
        await Save(next);
    }
    async Task SetMute(bool value)
    {
        var next = S.Copy();
        next["mute"] = value;
        foreach (var pair in next.O("walls"))
            if (pair.Value is Obj options) options["mute"] = value;
        await Save(next, false);
        wallOptions["mute"] = value;
        Draw();
    }
    void Inspector(Wall w)
    {
        inspector.Visibility = Visibility.Visible;
        var p = details;
        var keys = DisplayKeys(true);
        if (!keys.Contains(wallKey))
            wallKey = "*";
        if (optionsId != w.Path + wallKey)
        {
            optionsId = w.Path + wallKey;
            wallOptions = S.O("walls").O(wallKey).Copy();
            wallOptions["path"] = w.Path;
            wallOptions["source"] = w.Path;
            wallOptions["mute"] = S.B("mute", wallOptions.B("mute", true));
            if (w.Type != "image" && wallOptions.S("mode") == "tile")
                wallOptions["mode"] = "fill";
            if (wallKey != "*" && wallOptions.S("mode") == "span")
                wallOptions["mode"] = "fill";
        }
        var o = wallOptions;
        var preview = Act("", () => Run(() => Preview(w)));
        preview.Content = WallpaperPreview(w, Math.Round((PanelWidth - 41)*.6));
        preview.Padding = new Thickness(0);
        preview.BorderThickness = new Thickness(0);
        preview.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        preview.HorizontalAlignment = HorizontalAlignment.Stretch;
        Tip(preview,L("Preview","معاينة") + " · " + w.Name);
        if(!wallDetail)p.Children.Add(preview);
        var caption = Stack(4);
        caption.Children.Add(Txt(w.Name, 17, true));
        string descriptor = TypeName(w.Type) + (w.Resolution != "" ? "  ·  " + "\u2066" + w.Resolution + "\u2069" : "");
        if (w.Category.Length > 0) descriptor += "  ·  " + w.Category;
        caption.Children.Add(Txt(descriptor, 14, false, muted));
        if(!wallDetail)
            p.Children.Add(Pair(caption,IconBtn("\uE8A7",L("Wallpaper details","تفاصيل الخلفية"),()=>{wallDetail=true;JumpTop();})));
        else
        {
            p.Children.Add(Txt(L("Wallpaper properties","خصائص الخلفية"),17,true));
            Select(p,L("Display","الشاشة"),DisplayNames(true),Array.IndexOf(keys,wallKey),i=>{wallKey=keys[i];Draw();});
        }
        // One-shot for the selected image/display. Import/preview never
        // enters the Windows Colors path. The intent is consumed at Apply.
        ToggleSwitch? windowsAccent=null;
        string applyText = L("Set as Wallpaper","تعيين كخلفية");
        var apply = Btn(applyText, async () =>
        {
            if (!File.Exists(w.Path))
                throw new FileNotFoundException(L("File no longer exists.", "الملف لم يعد موجودًا."));
            string target=wallKey;
            bool requestWindowsAccent=w.Type=="image"&&ConsumeWindowsAccentIntent(w.Path,target,windowsAccent);
            var beforeAccent=requestWindowsAccent?ReadWindowsAccent():default;
            var changed = S.Copy();
            if (target == "*")
                changed["walls"] = new Obj();
            var walls = changed.O("walls");
            if (!changed.ContainsKey("walls"))
                changed["walls"] = walls;
            if (target != "*" && walls.O("*").S("mode") == "span")
                walls.Remove("*");
            var options = o.Copy();
            if (Path.GetExtension(w.Path).Equals(".webp", StringComparison.OrdinalIgnoreCase))
                options["path"] = await ConvertWebp(w.Path);
            walls[target] = options;
            await Save(changed, false,applyWallpaper:true);
            if (gallery) db.Add(w);
            db.Exec("UPDATE media SET used=$p0 WHERE path=$p1", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), w.Path);
            Draw();
            if(requestWindowsAccent&&!closed)
                await CompleteWindowsAccentApply(beforeAccent,w.Path,options.S("path"),target);
        }, true, "\uE7F4");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(apply,"Ouzen.Wallpaper.Apply");
        Tip(apply, applyText + " · " + DisplayNames(true)[Array.IndexOf(keys,wallKey)]);
        var chooser = FlyoutButton("\uE70D",L("Choose display","اختيار الشاشة"),DisplayMenu());
        p.Children.Add(SplitAction(apply, chooser, true));
        windowsAccent=AddWindowsAccentChoice(p,w,wallKey);
        if(w.Type == "image")
            p.Children.Add(Hint(L("Still wallpapers stay in Windows after Ouzen exits.", "تبقى الخلفيات الثابتة في ويندوز بعد الخروج من أوزن.")));
        if (wallKey != "*") p.Children.Add(Hint(DisplayNames(true)[Array.IndexOf(keys,wallKey)]));
        Line(p);
        if(!wallDetail)p.Children.Add(Txt(L("Wallpaper Properties","خصائص الخلفية"), 15, true));
        var modes = new List<string> { "fill", "fit", "stretch", "center" };
        if (w.Type == "image")
            modes.Add("tile");
        if (wallKey == "*")
            modes.Add("span");
        string[] translated = Ar ? ["ملء", "احتواء", "تمديد", "توسيط", "تجانب", "امتداد"] : ["Fill", "Fit", "Stretch", "Center", "Tile", "Span"];
        var labels = modes.Select(m => translated[Array.IndexOf(new[] { "fill", "fit", "stretch", "center", "tile", "span" }, m)]).ToArray();
        InlineChoice(p, L("Display mode", "وضع العرض"), labels, modes.IndexOf(o.S("mode","fill")), i => o["mode"]=modes[i]);
        int minutes = S.I("interval");
        int[] intervals = [0,5,15,30,60,-1];
        var names = intervals.Select(n => n == 0 ? L("Disabled","معطّل") : n < 0 ? L("Custom…","مخصّص…") : L($"{n} minutes", $"{n} دقيقة")).ToList();
        int pick = Array.IndexOf(intervals,minutes);
        if (pick < 0)
        {
            pick = names.Count;
            names.Add(L($"{minutes} minutes", $"{minutes} دقيقة"));
        }
        InlineChoice(p,L("Change wallpaper","تغيير الخلفية"),names.ToArray(),pick,
            i => { if (i < intervals.Length) Run(() => ChangeInterval(intervals[i])); });
        Line(p);
        p.Children.Add(Txt(L("General", "عام"), 15, true));
        var general = Stack(1);
        Toggle(general,L("Mute audio","كتم الصوت"), o.B("mute",true), v => Run(() => SetMute(v)));
        foreach (var (key, en, ar) in new[] { ("pauseFull","Pause when full screen","إيقاف عند ملء الشاشة"), ("pauseBattery","Pause on battery","إيقاف على البطارية") })
            Toggle(general, L(en,ar), S.B(key,true), v => Run(async () => { S[key] = v; await Save(); }));
        p.Children.Add(general);
        if (w.Type != "image")
        {
            Bool(p, L("Loop", "تكرار"), o, "loop", true);
            if (w.Type == "video")
                Choice(p, L("React to", "التفاعل مع"), o, "reaction", ["none", "mouse", "audio"], Ar ? ["بدون", "حركة المؤشر", "مستوى صوت الجهاز"] : ["None", "Mouse position", "Audio output level"]);
            if (w.Type == "video")
            {
                if(!wallDetail)RangeControl(p,L("Volume","مستوى الصوت"),o,"volume",30,0,100,"%");
            }
            Num(p, L("Speed %", "سرعة التشغيل %"), o, "speed", 100, 25, 200);
            int[] fps = [15, 24, 30, 60];
            Select(p, "FPS", fps.Select(x => x.ToString()).ToArray(), Array.IndexOf(fps, o.I("fps", 30)), i => o["fps"] = fps[i]);
        }
    }
    async Task<string> ConvertWebp(string path)
    {
        var dir = Path.Combine(Library.Root, "Converted");
        Directory.CreateDirectory(dir);
        var dest = Path.Combine(dir, Access.Id() + ".png");
        using var input = await (await StorageFile.GetFileFromPathAsync(path)).OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(input);
        if ((long)decoder.PixelWidth * decoder.PixelHeight > 70000000)
            throw new IOException("Image too large");
        using var bitmap = await decoder.GetSoftwareBitmapAsync();
        using var output = File.Create(dest).AsRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync();
        return dest;
    }
    async Task Slideshow()
    {
        var p = Stack();
        var data = S.Copy();
        var list = data.A("playlist");
        Num(p, L("Minutes between changes · 0 disables", "الفاصل بالدقائق، 0 للإيقاف"), data, "interval", 0, 0, 10080);
        Bool(p, L("Change at Windows sign-in", "تغيير عند تسجيل الدخول"), data, "changeStartup");
        var chosen = new Dictionary<string, CheckBox>();
        foreach (var w in vm.Walls)
        {
            var check = new CheckBox { Content = w.Name, IsChecked = list.Any(v => v?.ToString() == w.Path) };
            p.Children.Add(check);
            chosen[w.Path] = check;
        }
        if (await Dialog(L("Slideshow", "عرض الشرائح"), p, L("Save", "حفظ")))
        {
            list.Clear();
            foreach (var pair in chosen)
                if (pair.Value.IsChecked == true)
                    list.Add(pair.Key);
            if (list.Count == 0)
                data["interval"] = 0;
            await Save(data);
        }
    }
}
