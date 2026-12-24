using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Ouzen;

internal sealed partial class MainWindow
{
    Button QuickSearchButton()
    {
        var chord=AppShortcutLogic.Load(S,out _)["quick"];
        string caption=L("Quick search","بحث سريع")+(chord.Length==0?"":" ("+chord+")");
        var button=IconBtn("\uE721",caption,()=>_ = OpenQuickSearch(),root.ActualWidth>=1350);
        AutomationProperties.SetAutomationId(button,"Ouzen.Toolbar.QuickSearch");
        return button;
    }

    List<QuickTarget> QuickTargets()
    {
        var targets = QuickSearchLogic.Destinations.ToList();
        foreach (var widget in Widgets.Concat(LiveDesigns))
            targets.Add(new("catalog."+widget.id,widget.en,widget.ar,widget.id+" widget ويدجت أداة",
                QuickKind.CatalogWidget,"widgets",Value:widget.id));
        if (S["widgets"] is Arr saved)
            foreach (var item in saved.OfType<Obj>().Take(256))
            {
                string id = item.S("id"), type = item.S("type");
                if (id.Length is < 1 or > 128) continue;
                var definition = Widgets.Concat(LiveDesigns).FirstOrDefault(w=>w.id==type);
                string title = item.S("name");
                if (title.Length == 0) title = L(definition.en ?? "Widget",definition.ar ?? "ويدجت");
                if (title.Length > 160) title = title[..160];
                targets.Add(new("saved."+id,title,title,
                    (definition.en??"")+" "+(definition.ar??"")+" "+type+" edit widget customize تخصيص تعديل ويدجت",
                    QuickKind.SavedWidget,"widgets",Value:id));
            }
        return targets;
    }

    string QuickDetail(QuickTarget result) => result.Kind switch
    {
        QuickKind.Destination => result.Route == "settings" ? L("Open settings section","فتح قسم الإعدادات") :
            L("Open Ouzen section","فتح قسم أوزن"),
        QuickKind.CatalogWidget => L("Find this design in widget gallery","عرض هذا التصميم في معرض الويدجت"),
        QuickKind.SavedWidget => L("Edit this existing widget","تعديل الويدجت الموجودة"),
        QuickKind.OrganizerSearch => L("Search your active desktop organizer","البحث في منظّم سطح المكتب المفعّل"),
        QuickKind.StartShortcut => L("Start menu shortcut · confirmation required","اختصار قائمة ابدأ · يلزم التأكيد"),
        QuickKind.DesktopFile => L("Desktop file · confirmation required","ملف سطح المكتب · يلزم التأكيد"),
        QuickKind.DesktopFolder => L("Desktop folder · confirmation required","مجلد سطح المكتب · يلزم التأكيد"),
        _ => ""
    };

    async Task OpenQuickSearch()
    {
        if (modal || busy || closed || !ready || root.XamlRoot == null) return;
        modal = true;
        HideOrganizerInline();
        QuickTarget? chosen = null;
        using var cancel = new CancellationTokenSource();
        try
        {
            var local = new List<QuickTarget>();
            var destinations = QuickTargets();
            string favoritesFile=Path.Combine(Library.Root,"quick-favorites.json");
            var favorites=new HashSet<string>(StringComparer.Ordinal);
            bool favoritesAvailable=true, pinning=false, alive=true;
            string failure="";
            try { favorites.UnionWith(QuickSearchLogic.ReadFavorites(favoritesFile)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or FormatException or InvalidDataException)
            {
                favoritesAvailable=false;
                failure=L("Saved favorites could not be read. Existing data was not changed.","تعذّرت قراءة المفضلة المحفوظة؛ لم تتغيّر البيانات.");
            }

            var p = Stack(9);
            p.MaxWidth=Math.Clamp(root.ActualWidth-90,280,540);
            p.Children.Add(Hint(L("Find Ouzen settings, widgets, Start menu shortcuts and files directly on your desktop. Nothing is opened until you choose it.","ابحث في إعدادات أوزن والويدجت واختصارات ابدأ والملفات المباشرة على سطح المكتب. لا يُفتح شيء إلا عند اختيارك.")));
            var query=Field(p,L("Search everything","ابحث في أوزن وسطح المكتب"));
            query.MaxLength=160;
            query.PlaceholderText=L("Try startup, clock, theme…","جرّب: تشغيل، ساعة، ثيم…");
            AutomationProperties.SetAutomationId(query,"Ouzen.QuickSearch.Query");
            var filter=new ComboBox
            {
                ItemsSource=Ar?new[]{"الكل","أوزن","التطبيقات","ملفات سطح المكتب","المفضلة"}:
                    new[]{"All","Ouzen","Apps","Desktop files","Favorites"},
                SelectedIndex=0,HorizontalAlignment=HorizontalAlignment.Stretch,
                Background=Brush(elevated),Foreground=Brush(fg),BorderBrush=Brush(border),
                CornerRadius=new CornerRadius(13),FontFamily=InterfaceFont
            };
            AutomationProperties.SetName(filter,L("Search category","فئة البحث"));
            AutomationProperties.SetAutomationId(filter,"Ouzen.QuickSearch.Filter");
            p.Children.Add(filter);
            var info=Hint("");
            p.Children.Add(info);
            var list=new ListView
            {
                Height=Math.Clamp(root.ActualHeight-335,112,360),
                SelectionMode=ListViewSelectionMode.Single,
                IsItemClickEnabled=false,HorizontalContentAlignment=HorizontalAlignment.Stretch,
                Background=Brush(elevated),Foreground=Brush(fg),
                BorderBrush=Brush(border),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(13),
                FontFamily=InterfaceFont
            };
            AutomationProperties.SetName(list,L("Quick search results","نتائج البحث السريع"));
            AutomationProperties.SetAutomationId(list,"Ouzen.QuickSearch.Results");
            p.Children.Add(list);
            var pin=MakeButton("",false,"\uE734");
            pin.HorizontalAlignment=HorizontalAlignment.Stretch;
            AutomationProperties.SetAutomationId(pin,"Ouzen.QuickSearch.Favorite");
            p.Children.Add(pin);
            var d=new ContentDialog
            {
                XamlRoot=root.XamlRoot,Title=L("Quick search","البحث السريع"),
                Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    MaxHeight=Math.Max(180,root.ActualHeight-190)},
                PrimaryButtonText=L("Open selected","فتح المحدد"),
                CloseButtonText=L("Close","إغلاق"),
                DefaultButton=ContentDialogButton.Primary,
                FlowDirection=Reading,RequestedTheme=root.RequestedTheme,
                Background=Brush(surface),Foreground=Brush(fg),BorderBrush=Brush(border)
            };
            AutomationProperties.SetAutomationId(d,"Ouzen.QuickSearch.Dialog");

            bool startRequested=false, filesRequested=false, startLoading=false, filesLoading=false,
                startFailed=false, filesFailed=false;
            QuickTarget? Selected()=> (list.SelectedItem as ListViewItem)?.Tag as QuickTarget;
            bool IsApp(QuickTarget target)=>target.Kind==QuickKind.StartShortcut;
            bool IsFile(QuickTarget target)=>target.Kind is QuickKind.DesktopFile or QuickKind.DesktopFolder;
            bool IsOuzen(QuickTarget target)=>!IsApp(target)&&!IsFile(target);

            void UpdateSelected()
            {
                var selected=Selected();
                bool can=selected!=null && QuickSearchLogic.CanFavorite(selected) && favoritesAvailable;
                bool added=can && favorites.Contains(selected!.Id);
                string label=added?L("Remove from favorites","إزالة من المفضلة"):L("Add to favorites","إضافة إلى المفضلة");
                pin.Content=label;
                AutomationProperties.SetName(pin,label);
                pin.IsEnabled=can&&!pinning;
                pin.Visibility=can?Visibility.Visible:Visibility.Collapsed;
                d.IsPrimaryButtonEnabled=selected!=null&&!pinning;
            }
            void Render()
            {
                if (!alive || closed) return;
                var last=Selected()?.Id;
                var text=query.Text.Trim();
                bool empty=QuickSearchLogic.Normalize(text).Length==0;
                var all=destinations.Concat(local).ToList();
                if (!empty && vm.Organizer.B("ready"))
                    all.Add(new("organizer.search",L("Search in desktop organizer: ","البحث في منظّم سطح المكتب: ")+text,
                        L("Search in desktop organizer: ","البحث في منظّم سطح المكتب: ")+text,text,QuickKind.OrganizerSearch,Value:text));
                var filtered=all.Where(t=>filter.SelectedIndex switch
                {
                    1=>IsOuzen(t),2=>IsApp(t),3=>IsFile(t),4=>favorites.Contains(t.Id),
                    _=>!empty || t.Kind==QuickKind.Destination
                });
                // Keep file names private until a user types or picks Apps/files.
                var ranked=filtered.Select(t=>(target:t,score:QuickSearchLogic.Score(t,text,Ar,favorites)))
                    .Where(v=>v.score>=0)
                    .OrderByDescending(v=>v.score)
                    .ThenBy(v=>empty ? (v.target.Kind==QuickKind.Destination?0:1):0)
                    .ThenBy(v=>v.target.Title(Ar),StringComparer.CurrentCultureIgnoreCase)
                    .Take(60).Select(v=>v.target).ToList();
                list.Items.Clear();
                foreach (var target in ranked)
                {
                    var title=target.Title(Ar);
                    var row=Stack(2);
                    row.Children.Add(Txt(title,15,true));
                    string detail=QuickDetail(target)+(favorites.Contains(target.Id)?L(" · Favorite"," · مفضلة"):"");
                    row.Children.Add(Txt(detail,11,false,muted,true));
                    var item=new ListViewItem{Content=row,Tag=target,MinHeight=45,
                        HorizontalContentAlignment=HorizontalAlignment.Stretch};
                    AutomationProperties.SetName(item,title+" · "+detail);
                    if(QuickSearchLogic.CanFavorite(target))
                        AutomationProperties.SetAutomationId(item,"Ouzen.QuickSearch.Result."+target.Id);
                    list.Items.Add(item);
                }
                int index=ranked.FindIndex(x=>x.Id==last);
                list.SelectedIndex=index>=0?index:ranked.Count>0?0:-1;
                bool loading=startLoading||filesLoading;
                info.Text=failure.Length>0?failure:
                    loading?L("Reading local shortcut and desktop names…","جارٍ قراءة أسماء الاختصارات والملفات المحلية…"):
                    startFailed||filesFailed?L("Some local locations were unavailable. Ouzen search is still available.","تعذّر الوصول إلى بعض المواقع المحلية؛ بحث أوزن متاح."):
                    ranked.Count==0?filter.SelectedIndex==4?L("No favorites match. Pin a setting from All or Ouzen.","لا توجد مفضلة مطابقة؛ ثبّت إعدادًا من الكل أو أوزن."):
                        L("No matching results.","لا توجد نتائج مطابقة."):
                    L("Choose a result. Up / down, then Enter.","اختر نتيجة بالسهم لأعلى أو لأسفل ثم Enter.");
                UpdateSelected();
            }

            async Task Scan(bool start)
            {
                if (start) { if(startRequested)return;startRequested=true;startLoading=true; }
                else { if(filesRequested)return;filesRequested=true;filesLoading=true; }
                Render();
                try
                {
                    var found=await Task.Run(()=>QuickSearchFiles.Find(start,cancel.Token),cancel.Token);
                    if(alive&&!closed)local.AddRange(found);
                }
                catch(OperationCanceledException) { }
                catch(Exception) { if(start)startFailed=true;else filesFailed=true; }
                finally
                {
                    if(start)startLoading=false;else filesLoading=false;
                    Render();
                }
            }
            void MaybeScan()
            {
                if(!alive||closed)return;
                bool typed=QuickSearchLogic.Normalize(query.Text).Length!=0;
                if (filter.SelectedIndex==2 || filter.SelectedIndex==0&&typed) _=Scan(true);
                if (filter.SelectedIndex==3 || filter.SelectedIndex==0&&typed) _=Scan(false);
            }

            var queryDelay=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(140)};
            void Choose()
            {
                if(queryDelay.IsEnabled){queryDelay.Stop();Render();MaybeScan();return;}
                if (pinning || Selected() is not QuickTarget target) return;
                chosen=target;
                d.Hide();
            }

            pin.Click+=async (_,_) =>
            {
                if(queryDelay.IsEnabled){queryDelay.Stop();Render();MaybeScan();return;}
                if(pinning||Selected() is not QuickTarget target||!QuickSearchLogic.CanFavorite(target)||!favoritesAvailable)return;
                pinning=true; UpdateSelected();
                try
                {
                    bool enable=!favorites.Contains(target.Id);
                    if(enable&&favorites.Count>=QuickSearchLogic.FavoriteLimit)
                    {
                        failure=L("You can save up to 16 shortcuts. Remove an old favorite first.","يمكن حفظ 16 اختصارًا؛ أزل مفضلة قديمة أولًا.");
                        return;
                    }
                    var after=await Task.Run(()=>QuickSearchLogic.SetFavorite(favoritesFile,target.Id,enable));
                    favorites.Clear();favorites.UnionWith(after);
                    failure="";
                }
                catch(Exception)
                {
                    failure=L("Could not change favorites. Existing shortcuts were kept.","تعذّر تعديل المفضلة؛ احتُفظ بالاختصارات الحالية.");
                }
                finally {pinning=false;Render();}
            };
            queryDelay.Tick+=(_,_)=>{queryDelay.Stop();Render();MaybeScan();};
            query.TextChanged+=(_,_)=>{queryDelay.Stop();queryDelay.Start();};
            filter.SelectionChanged+=(_,_)=>{Render();MaybeScan();};
            list.SelectionChanged+=(_,_)=>UpdateSelected();
            query.KeyDown+=(_,e)=>
            {
                if(e.Key==VirtualKey.Down||e.Key==VirtualKey.Up)
                {
                    if(list.Items.Count>0)
                    {
                        int step=e.Key==VirtualKey.Down?1:-1;
                        list.SelectedIndex=Math.Clamp(list.SelectedIndex+step,0,list.Items.Count-1);
                        list.ScrollIntoView(list.SelectedItem);
                    }
                    e.Handled=true;
                }
                else if(e.Key==VirtualKey.Enter)
                {
                    // Do not open a stale highlighted result before a pending
                    // search debounce has run.
                    if(queryDelay.IsEnabled){queryDelay.Stop();Render();MaybeScan();}
                    else Choose();
                    e.Handled=true;
                }
            };
            list.KeyDown+=(_,e)=>{if(e.Key==VirtualKey.Enter){Choose();e.Handled=true;}};
            d.PrimaryButtonClick+=(_,e)=>
            {
                if(queryDelay.IsEnabled){queryDelay.Stop();Render();MaybeScan();e.Cancel=true;}
                else if(pinning||Selected() is not QuickTarget target)e.Cancel=true;
                else chosen=target;
            };
            d.Closing+=(_,e)=>{if(pinning)e.Cancel=true;};
            d.Opened+=(_,_)=>{query.Focus(FocusState.Programmatic);query.SelectAll();};
            Render();
            try { await d.ShowAsync(); }
            finally {alive=false;queryDelay.Stop();cancel.Cancel();}
        }
        catch(Exception e) {if(!closed)Warn(L("Quick search is unavailable: ","البحث السريع غير متاح: ")+e.GetType().Name);}
        finally {modal=false;}

        if(chosen!=null&&!closed&&!busy)
            QuickNavigate(chosen);
    }

    void QuickNavigate(QuickTarget target)
    {
        if(target.Kind==QuickKind.Destination)
        {
            if(!QuickSearchLogic.IsFavoriteId(target.Id))return;
            Go(target.Route);
            if(vm.Page==target.Route && target.Tab.Length>0){tab=target.Tab;JumpTop();}
            return;
        }
        if(target.Kind==QuickKind.SavedWidget)
        {
            if(S["widgets"] is not Arr saved || !saved.OfType<Obj>().Any(x=>x.S("id")==target.Value))
            {Warn(L("This widget no longer exists.","لم تعد هذه الويدجت موجودة."));return;}
            Go("widgets");selectedId=target.Value;widgetEditor=true;JumpTop();return;
        }
        if(target.Kind==QuickKind.CatalogWidget)
        {
            if(!Widgets.Concat(LiveDesigns).Any(w=>w.id==target.Value))return;
            Go("widgets"); widgetEditor=false;liveMode=LiveDesign(target.Value);arabicMode=ArabicDesign(target.Value);collectionMode=CollectionWidgetDesigns.Is(target.Value);collectionGroup=0;tab="";
            vm.Query=target.Value;search.Text=target.Value;JumpTop();return;
        }
        if(target.Kind==QuickKind.OrganizerSearch)
        {
            Run(async()=>{await OrganizerCli("peek","start","--search",target.Value);});return;
        }
        // No typed input becomes a shell argument. The user must select an
        // enumerated Start/desktop entry, confirm its exact local path, and
        // it must still satisfy the original root/type/reparse policy.
        Run(async()=>
        {
            if(!QuickSearchFiles.CanOpen(target))
            { Warn(L("This local result is no longer available.","هذه النتيجة المحلية لم تعد متاحة."));return; }
            if(!await Confirm(L("Open this local item?","هل تريد فتح هذا العنصر المحلي؟")+"\n"+target.Value))return;
            if(!QuickSearchFiles.CanOpen(target))
            { Warn(L("This local result changed.","تغيّرت هذه النتيجة المحلية."));return; }
            Open(target.Value);
        });
    }
}
