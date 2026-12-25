using Microsoft.UI.Xaml.Automation;
using Windows.Foundation;
namespace Ouzen;

internal sealed partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential)]
    struct StudioPowerStatus
    {
        public byte ACLineStatus,BatteryFlag,BatteryLifePercent,SystemStatusFlag;
        public uint BatteryLifeTime,BatteryFullLifeTime;
    }
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool GetSystemPowerStatus(out StudioPowerStatus status);
    static int StudioBattery() => GetSystemPowerStatus(out var power) &&
        power.BatteryFlag!=255 && (power.BatteryFlag&128)==0 && power.BatteryLifePercent<=100
            ? power.BatteryLifePercent : -1;
    string StudioName(string part) => part switch
    {
        "clock"=>L("Local time","الوقت المحلي"),
        "weather"=>L("Weather · saved","الطقس · قراءة محفوظة"),
        "battery"=>L("Battery","البطارية"),
        _=>L("Media controls","التحكم بالوسائط")
    };

    // A single lightweight composition preview is used in both the studio
    // and the existing desktop widget editor. No sample weather/track data.
    FrameworkElement StudioArt(Obj value,List<Action>? refresh=null)
    {
        string bg=CardBackground(value),ink=value.S("fg",value.B("night",true)?"#FFFFFF":"#131623");
        string mark=value.S("accent",value.B("night",true)?"#92B5FF":"#184FE5");
        var parts=StudioLogic.Parts(value);
        var content=Stack(8);
        if(parts.Length==0)
            content.Children.Add(Txt(L("Choose at least one component","اختر عنصرًا واحدًا على الأقل"),15,true,ink,true));
        else
        {
            int columns=StudioLogic.Grid(value)&&parts.Length>1?2:1;
            for(int i=0;i<parts.Length;i+=columns)
            {
                var row=new Grid { ColumnSpacing=8,FlowDirection=Reading };
                int count=Math.Min(columns,parts.Length-i);
                for(int j=0;j<count;j++)row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
                for(int j=0;j<count;j++)
                {
                    var part=parts[i+j];var cell=Stack(2);
                    var title=Txt(StudioName(part),12,true,ink,true);
                    cell.Children.Add(title);
                    if(part=="media")
                    {
                        var controls=Row(14);
                        controls.HorizontalAlignment=HorizontalAlignment.Center;
                        controls.FlowDirection=FlowDirection.LeftToRight;
                        foreach(var icon in new[]{"\uE892","\uE768","\uE893"})
                            controls.Children.Add(new Border{CornerRadius=new(14),Width=30,Height=30,
                                Background=Brush(ink,24),Child=Symbol(icon,14,ink)});
                        cell.Children.Add(controls);
                    }
                    else
                    {
                        var detail=Txt("",part=="weather"?17:23,true,mark,true);
                        detail.HorizontalAlignment=HorizontalAlignment.Center;
                        AutomationProperties.SetAutomationId(detail,"Ouzen.Studio.Value."+part);
                        cell.Children.Add(detail);
                        if(part=="weather")
                        {
                            string reading=StudioLogic.Weather(value.S("studioWeather"));
                            var point=reading.IndexOf('·');
                            detail.Text=point<0?L("No saved reading","لا توجد قراءة محفوظة"):reading[..point].Trim();
                            if(point>=0)cell.Children.Add(Txt(reading[(point+1)..].Trim(),10,false,ink,true));
                        }
                        else if(part=="clock")
                        {
                            void UpdateTime()=>detail.Text=DateTime.Now.ToString("HH:mm",CultureInfo.InvariantCulture);
                            UpdateTime();refresh?.Add(UpdateTime);
                        }
                        else
                        {
                            void UpdatePower()
                            {
                                var power=StudioBattery();detail.Text=power<0?"—":power+"%";
                            }
                            UpdatePower();refresh?.Add(UpdatePower);
                        }
                    }
                    var tile=new Border{CornerRadius=new(14),Padding=new(10,5,10,5),Background=Brush(ink,15),Child=cell};
                    row.Children.Add(tile);Grid.SetColumn(tile,j);
                }
                content.Children.Add(row);
            }
        }
        var frame=new Border{Width=330,Padding=new(12),CornerRadius=new(22),Background=Brush(bg),BorderBrush=Brush(ink,30),
            BorderThickness=new(1),Child=content};
        return new Viewbox{Stretch=Stretch.Uniform,Child=frame,MaxWidth=330,HorizontalAlignment=HorizontalAlignment.Center};
    }

    async Task OpenWidgetStudio(Obj? existing=null)
    {
        if(Kind!="widgets")return;
        string originalId=existing.S("id");
        var draft=existing?.Copy()??new Obj {["name"]=L("My widget","الويدجت الخاص بي"),["night"]=cardDark??!light,
            ["studioParts"]="clock,battery",["studioLayout"]="grid"};
        var order=StudioLogic.Parts(draft).ToList();
        var page=Stack(12);
        page.Children.Add(Hint(L("Combine real sources in one card. Choose the elements and order, preview, then save. No desktop widget changes until you save.",
            "اجمع مصادر حقيقية في بطاقة واحدة. اختر العناصر وترتيبها، عاين ثم احفظ. لن يتغيّر سطح المكتب حتى الحفظ.")));
        var name=Field(page,L("Widget name","اسم الويدجت"),draft.S("name"));
        name.MaxLength=80;AutomationProperties.SetAutomationId(name,"Ouzen.Studio.Name");
        var plate=new Border{CornerRadius=new(16),Padding=new(8),Background=Brush(elevated),MinHeight=100};
        AutomationProperties.SetAutomationId(plate,"Ouzen.Studio.Preview");
        var liveUpdates=new List<Action>();
        var partsPanel=Stack(6);
        var layout=Select(page,L("Arrangement","التخطيط"),[L("Vertical stack","ترتيب رأسي"),L("Compact grid","شبكة مدمجة")],StudioLogic.Grid(draft)?1:0);
        AutomationProperties.SetAutomationId(layout,"Ouzen.Studio.Layout");
        page.Children.Add(Txt(L("Live preview","معاينة مباشرة"),17,true));
        page.Children.Add(plate);
        page.Children.Add(Txt(L("Components and order","العناصر وترتيبها"),17,true));
        // An accessible live order label reflects the real editable draft,
        // not a test-only flag. It also helps keyboard and screen-reader users.
        var orderLabel=Txt("",12,true,muted,true);
        AutomationProperties.SetAutomationId(orderLabel,"Ouzen.Studio.DraftOrder");
        page.Children.Add(orderLabel);
        page.Children.Add(partsPanel);
        var weatherPanel=Stack(5);
        page.Children.Add(weatherPanel);
        // Retain the current saved snapshot, then allow choosing a snapshot from
        // an existing weather/forecast widget. No silent location/network lookup.
        var readings=new List<(string name,string data)>{(L("No saved reading","بدون قراءة محفوظة"),"")};
        var oldWeather=StudioLogic.Weather(draft.S("studioWeather"));
        if(oldWeather!="")readings.Add((L("Keep current saved reading","الاحتفاظ بالقراءة الحالية"),oldWeather));
        foreach(var src in S.A("widgets").OfType<Obj>().Where(w=>(w.S("type") is "weather" or "forecast")||CollectionWidgetDesigns.Weather(w.S("type"))))
        {
            var data=StudioLogic.Weather(src.S("text"));
            if(data!=""&&!readings.Any(x=>x.data==data))readings.Add((src.S("name",StudioName("weather"))+" · "+(readings.Count),data));
        }
        // A saved snapshot is intentionally immutable until the user explicitly
        // refreshes a standard weather widget and chooses its new reading.
        weatherPanel.Children.Add(Hint(L("Weather uses a saved reading from a Weather/Forecast widget, with its original timestamp. Fetch or refresh there first; no automatic location lookup.",
            "الطقس يستخدم قراءة محفوظة من ويدجت الطقس أو التوقعات مع وقتها الأصلي. اجلب أو حدّث القراءة هناك أولاً؛ لا بحث تلقائي عن الموقع.")));
        var snapshot=Select(weatherPanel,L("Saved weather source","مصدر الطقس المحفوظ"),readings.Select(x=>x.name).ToArray(),oldWeather!=""?1:0);
        AutomationProperties.SetAutomationId(snapshot,"Ouzen.Studio.Weather");
        var status=Hint("");page.Children.Add(status);
        var dialog=new ContentDialog{XamlRoot=root.XamlRoot,Title=L("Widget Studio","استوديو الويدجت"),
            Background=Brush(surface),Foreground=Brush(fg),BorderBrush=Brush(border),
            Content=new ScrollViewer{Content=page,MaxHeight=Math.Max(180,root.ActualHeight-245),VerticalScrollBarVisibility=ScrollBarVisibility.Auto},
            PrimaryButtonText=L("Save widget","حفظ الويدجت"),CloseButtonText=L("Cancel","إلغاء"),
            DefaultButton=ContentDialogButton.Primary,FlowDirection=Reading,RequestedTheme=root.RequestedTheme};
        dialog.Opened+=(_,_)=>AnimatePopup(dialog.Content as FrameworkElement);
        void Validate()=>dialog.IsPrimaryButtonEnabled=order.Count>0&&StudioLogic.GoodName(name.Text.Trim());
        name.TextChanged+=(_,_)=>Validate();
        void Preview()
        {
            draft["studioParts"]=StudioLogic.Encode(order);
            orderLabel.Text=L("Order: ","الترتيب: ")+string.Join(" · ",order.Select(StudioName));
            AutomationProperties.SetItemStatus(orderLabel,StudioLogic.Encode(order));
            draft["studioLayout"]=layout.SelectedIndex==1?"grid":"stack";
            draft["studioWeather"]=readings[Math.Max(0,snapshot.SelectedIndex)].data;
            weatherPanel.Visibility=order.Contains("weather")?Visibility.Visible:Visibility.Collapsed;
            liveUpdates.Clear();plate.Child=StudioArt(draft,liveUpdates);Validate();
            status.Text=order.Count==0?L("Select at least one component.","اختر عنصرًا واحدًا على الأقل."):
                L("Media buttons on the desktop control Windows media. Preview buttons do not send commands.","تتحكم أزرار الوسائط على سطح المكتب بوسائط ويندوز. أزرار المعاينة لا ترسل أوامر.");
        }
        string? draggedPart=null;
        uint dragPointer=0;
        Point dragStart=default;
        var selectedRows=new Dictionary<string,Grid>(StringComparer.Ordinal);
        // Keep the gesture inside the editor's pointer capture. The OS drag
        // service and arbitrary external data packages are not needed. This
        // mirrors existing native pointer-capture layout editing elsewhere.
        page.Children.Insert(page.Children.IndexOf(partsPanel),Hint(L("Grab a component's handle and drop it on another selected row; or use the arrow buttons.","اسحب مقبض العنصر وأسقطه على صف محدد آخر، أو استخدم أزرار الأسهم.")));
        void ClearDrag()
        {
            draggedPart=null;dragPointer=0;
            foreach(var r in selectedRows.Values)r.Background=null;
        }
        string? Target(Point point)
        {
            if(draggedPart==null)return null;
            var rows=new List<(string id,double left,double top,double width,double height)>();
            foreach(var pair in selectedRows){
                if(!pair.Value.IsLoaded||pair.Value.ActualWidth<=0||pair.Value.ActualHeight<=0)continue;
                var transform=pair.Value.TransformToVisual(partsPanel);
                var bounds=transform.TransformBounds(new Rect(0,0,pair.Value.ActualWidth,pair.Value.ActualHeight));
                rows.Add((pair.Key,bounds.X,bounds.Y,bounds.Width,bounds.Height));
            }
            return AdvancedWidgetLogic.DragTarget(draggedPart,dragStart.X,dragStart.Y,point.X,point.Y,rows);
        }
        void BuildParts()
        {
            ClearDrag();selectedRows.Clear();
            partsPanel.Children.Clear();
            foreach(string part in order.Concat(StudioLogic.ValidParts.Where(x=>!order.Contains(x))).ToArray())
            {
                bool selected=order.Contains(part);
                var check=new CheckBox{Content=StudioName(part),IsChecked=selected,MinWidth=0,FontFamily=InterfaceFont};
                AutomationProperties.SetAutomationId(check,"Ouzen.Studio.Part."+part);
                check.Checked+=(_,_)=>{if(!order.Contains(part)){order.Add(part);BuildParts();Preview();}};
                check.Unchecked+=(_,_)=>{if(order.Remove(part)){BuildParts();Preview();}};
                var buttons=Row(2);
                if(selected)
                {
                    int at=order.IndexOf(part);
                    void Move(int offset)
                    {
                        int from=order.IndexOf(part),to=from+offset;
                        if(from<0||to<0||to>=order.Count)return;
                        (order[from],order[to])=(order[to],order[from]);BuildParts();Preview();
                    }
                    var up=IconBtn("\uE74A",L("Move earlier","تحريك للأعلى"),()=>Move(-1));
                    var down=IconBtn("\uE74B",L("Move later","تحريك للأسفل"),()=>Move(1));
                    up.IsEnabled=at>0;down.IsEnabled=at<order.Count-1;
                    AutomationProperties.SetAutomationId(up,"Ouzen.Studio.Up."+part);
                    AutomationProperties.SetAutomationId(down,"Ouzen.Studio.Down."+part);
                    buttons.Children.Add(up);buttons.Children.Add(down);
                }
                var row=Pair(check,buttons);
                if(selected){
                    selectedRows[part]=row;
                    // The border receives all pointer input (the decorative
                    // accessible Button child does not intercept the gesture).
                    var child=new Button{Content=Symbol("\uE7C7",15,muted),Background=Brush(elevated),Padding=new Thickness(6),
                        MinWidth=30,IsHitTestVisible=false,IsTabStop=false};
                    AutomationProperties.SetAutomationId(child,"Ouzen.Studio.DragHandle."+part);
                    AutomationProperties.SetName(child,L("Drag to reorder: ","اسحب لإعادة ترتيب: ")+StudioName(part));
                    var handle=new Border{Child=child,Background=Brush(elevated),CornerRadius=new CornerRadius(8)};
                    Tip(handle,L("Drag to reorder","اسحب لإعادة الترتيب"));
                    buttons.Children.Insert(0,handle);
                    AutomationProperties.SetAutomationId(row,"Ouzen.Studio.Drag."+part);
                    handle.PointerPressed+=(_,e)=>{
                        if(draggedPart!=null||!e.GetCurrentPoint(handle).Properties.IsLeftButtonPressed)return;
                        if(!handle.CapturePointer(e.Pointer))return;
                        draggedPart=part;dragPointer=e.Pointer.PointerId;dragStart=e.GetCurrentPoint(partsPanel).Position;
                        row.Background=Brush(accent,30);e.Handled=true;
                    };
                    handle.PointerMoved+=(_,e)=>{
                        if(draggedPart!=part||dragPointer!=e.Pointer.PointerId)return;
                        string? target=Target(e.GetCurrentPoint(partsPanel).Position);
                        foreach(var pair in selectedRows)pair.Value.Background=pair.Key==target?Brush(accent,60):
                            pair.Key==part?Brush(accent,30):null;
                        e.Handled=true;
                    };
                    handle.PointerReleased+=(_,e)=>{
                        if(draggedPart!=part||dragPointer!=e.Pointer.PointerId)return;
                        string? target=Target(e.GetCurrentPoint(partsPanel).Position);
                        ClearDrag();handle.ReleasePointerCapture(e.Pointer);e.Handled=true;
                        if(target!=null&&AdvancedWidgetLogic.Move(order,part,target)){
                            BuildParts();Preview();
                            Program.Log("Studio component order changed by drag: "+StudioLogic.Encode(order));
                        }
                    };
                    handle.PointerCaptureLost+=(_,_)=>{if(draggedPart==part)ClearDrag();};
                    handle.PointerCanceled+=(_,_)=>{if(draggedPart==part)ClearDrag();};
                }
                partsPanel.Children.Add(row);
            }
        }
        layout.SelectionChanged+=(_,_)=>Preview();snapshot.SelectionChanged+=(_,_)=>Preview();
        BuildParts();Preview();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        timer.Tick+=(_,_)=>{foreach(var tick in liveUpdates)tick();};
        bool saved;
        if(modal)return;
        modal=true;
        try{timer.Start();saved=await dialog.ShowAsync()==ContentDialogResult.Primary;}
        finally{timer.Stop();liveUpdates.Clear();modal=false;}
        if(!saved)return;
        // The selected configuration is bounded and validated before persistence.
        var title=name.Text.Trim();
        if(order.Count==0||!StudioLogic.GoodName(title))
        {
            Warn(L("Enter a valid name and select at least one component; the widget was not changed.",
                "أدخل اسمًا صالحًا واختر عنصرًا واحدًا على الأقل؛ لم يتغيّر الويدجت."));
            return;
        }
        string weather=readings[Math.Max(0,snapshot.SelectedIndex)].data;
        if(originalId!="")
        {
            // Apply only composition fields to the current matching ID; preserve
            // unrelated appearance, position and other widget edits.
            var current=S.A("widgets").OfType<Obj>().Where(v=>v.S("id")==originalId&&v.S("type")=="composition").ToArray();
            if(current.Length!=1)throw new InvalidOperationException(L("The widget changed. Reopen the editor.","تغيّر الويدجت. أعد فتح المحرّر."));
            selectedId=originalId;
            await Mutate(a=>StudioLogic.Set(a.OfType<Obj>().Single(v=>v.S("id")==originalId),title,order,layout.SelectedIndex==1,weather));
        }
        else
        {
            int n=S.A("widgets").Count;
            var v=new Obj{["id"]=Access.Id(),["type"]="composition",["enabled"]=true,
                ["x"]=32+n%4*32,["y"]=40+n%6*50,["width"]=340,
                ["height"]=layout.SelectedIndex==1?(order.Count>2?250:154):Math.Max(154,order.Count*90+18),
                ["items"]=new Arr(),["face"]="studio",["night"]=draft.B("night",true),["title"]=false,
                ["radius"]=22,["font"]="Harmattan",["opacity"]=100,["refresh"]=5};
            StudioLogic.Set(v,title,order,layout.SelectedIndex==1,weather);
            selectedId=v.S("id");widgetEditor=true;scroll.ChangeView(null,0,null,true);
            await Mutate(a=>a.Add(v));
        }
    }
}
