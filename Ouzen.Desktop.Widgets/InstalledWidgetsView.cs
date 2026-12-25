using Microsoft.UI.Xaml.Automation;

namespace Ouzen;

internal sealed partial class MainWindow
{
    string installedWidgetQuery="";
    int installedWidgetPage;

    void WidgetSections(bool installed,int count)
    {
        ++galleryGeneration; // cancel queued library rows when opening the installed section
        var library=Act(L("Widget library","مكتبة الويدجت"),()=>{
            if(!widgetEditor)return;
            widgetEditor=false;tab="0";JumpTop();
        },!installed,"\uECA5");
        var mine=Act(L("My widgets","الويدجت المضافة")+" · "+count,()=>{
            if(widgetEditor)return;
            widgetEditor=true;installedWidgetPage=0;installedWidgetQuery="";JumpTop();
        },installed,"\uE70F");
        AutomationProperties.SetAutomationId(library,"Ouzen.Widgets.Library");
        AutomationProperties.SetAutomationId(mine,"Ouzen.Widgets.Installed");
        // Keep the established automation name for the existing editing entry point.
        AutomationProperties.SetName(mine,L("Edit widgets","تعديل الويدجت"));
        AutomationProperties.SetItemStatus(mine,installed?L("Selected","محدد"):"");
        AutomationProperties.SetItemStatus(library,!installed?L("Selected","محدد"):"");
        heading.Children.Add(Strip(library,mine));
        if(installed)WidgetPackActions(heading);
    }

    string WidgetDesignName(string type)
    {
        if(type=="composition")return L("Composition","تركيب مخصص");
        var design=Widgets.Concat(LiveDesigns).FirstOrDefault(w=>w.id==type);
        return design.id==null?type:L(design.en,design.ar);
    }

    string WidgetGlyph(string type)=>Widgets.Concat(LiveDesigns).FirstOrDefault(w=>w.id==type).glyph??"\uECA5";

    void InstalledWidgets(Obj active)
    {
        var section=Section(L("My widgets","الويدجت المضافة"),
            L("Select a widget you have already placed, including hidden widgets. Edit its appearance and content in the properties panel.",
                "اختر ويدجت أضفته من قبل، حتى لو كان مخفيًا. حرّر مظهره ومحتواه من لوحة الخصائص."));
        var searchBox=Field(section,L("Find an added widget","بحث في الويدجت المضافة"),installedWidgetQuery);
        AutomationProperties.SetAutomationId(searchBox,"Ouzen.Widgets.InstalledSearch");
        var results=Stack(6);
        section.Children.Add(results);
        const int pageSize=6;
        void Fill()
        {
            if(closed)return;
            results.Children.Clear();
            var matches=S.A("widgets").OfType<Obj>().Where(w=>InstalledWidgetLogic.Matches(w,installedWidgetQuery,WidgetDesignName(w.S("type")))).ToArray();
            int pages=Math.Max(1,(matches.Length+pageSize-1)/pageSize);
            installedWidgetPage=Math.Clamp(installedWidgetPage,0,pages-1);
            if(matches.Length==0)
            {
                results.Children.Add(Hint(L("No added widgets match this search.","لا توجد ويدجت مضافة تطابق البحث.")));
                return;
            }
            int n=installedWidgetPage*pageSize;
            var slots=new List<UIElement>();
            foreach(var widget in matches.Skip(n).Take(pageSize))
            {
                string id=widget.S("id"),type=widget.S("type");
                bool selected=id==active.S("id");
                string state=widget.B("enabled",true)?L("Enabled","مفعّل"):L("Hidden","مخفي");
                if(widget.B("locked"))state+=" · "+L("Locked","مقفول");
                string title=widget.S("name",WidgetDesignName(type));
                string face=widget.S("face") switch {
                    "dots"=>L("Dots","منقّط"),
                    "live"=>L("Live","حي"),
                    _=>L("Studio","ناعم")
                };
                var desc=Stack(2);
                desc.Children.Add(Txt(title,15,true,null,true));
                desc.Children.Add(Txt(WidgetDesignName(type)+" · "+face,12,false,muted,true));
                desc.Children.Add(Txt(state,12,false,muted,true));
                var lead=new Border{Width=38,Height=38,VerticalAlignment=VerticalAlignment.Center,CornerRadius=new(12),
                    Background=Brush(CardBackground(widget)),Child=Symbol(WidgetGlyph(type),19,widget.B("night",true)?"#FFFFFF":"#131623")};
                var tile=Tile(title,Pair(desc,lead,8),()=>{
                    if(busy||modal||closed)return;
                    selectedId=id;Draw();
                },selected,10);
                AutomationProperties.SetAutomationId(tile,"Ouzen.Widgets.Instance."+id);
                AutomationProperties.SetName(tile,title+" · "+state);
                AutomationProperties.SetItemStatus(tile,selected?L("Selected","محدد"):"");
                slots.Add(tile);
            }
            results.Children.Add(Across(slots,WidthAvailable>=555?2:1,7));
            if(pages<=1)return;
            var pageButtons=Row(6);
            var previous=Act(L("Previous","السابق"),()=>{installedWidgetPage--;Fill();});
            var next=Act(L("Next","التالي"),()=>{installedWidgetPage++;Fill();});
            previous.IsEnabled=installedWidgetPage>0;
            next.IsEnabled=installedWidgetPage<pages-1;
            pageButtons.Children.Add(previous);
            pageButtons.Children.Add(Txt($"{installedWidgetPage+1} / {pages}",13,true));
            pageButtons.Children.Add(next);
            results.Children.Add(pageButtons);
        }
        searchBox.TextChanged+=(_,_)=>{
            installedWidgetQuery=searchBox.Text;installedWidgetPage=0;Fill();
        };
        Fill();
    }

    // A bounded, event-lifetime preview of the current draft (not a second
    // desktop widget). The desktop stays unchanged until Apply or Save.
    void WidgetDraftPreview(StackPanel owner,Obj draft)
    {
        owner.Children.Add(Txt(L("Appearance preview","معاينة المظهر"),15,true));
        var plate=new Border{CornerRadius=new(14),Padding=new(6),Background=Brush(elevated),
            Height=118};
        AutomationProperties.SetAutomationId(plate,"Ouzen.Widgets.InstancePreview");
        owner.Children.Add(plate);
        var previewName=Txt(draft.S("name",WidgetDesignName(draft.S("type"))),12,true,muted,true);
        AutomationProperties.SetAutomationId(previewName,"Ouzen.Widgets.InstancePreviewName");
        owner.Children.Add(previewName);
        owner.Children.Add(Hint(L("Visual preview only. Apply to update this widget; live controls work on the desktop.",
            "معاينة للشكل فقط. طبّق لتحديث الويدجت؛ التحكم الحي على سطح المكتب.")));
        string last="";
        void Paint()
        {
            string type=draft.S("type");
            double width=Math.Clamp(draft.I("width",260),96,1600),height=Math.Clamp(draft.I("height",120),52,1600);
            double scale=Math.Min(208/width,93/height);
            double w=Math.Max(8,width*scale),h=Math.Max(8,height*scale);
            string background=CardBackground(draft);
            string ink=draft.S("fg",draft.B("night",true)?"#FFFFFF":"#131623");
            string style=draft.S("style","modern");
            int alpha=style switch {"transparent"=>55,"glass"=>168,"outline"=>68,_=>250};
            double radius=draft.B("island") || type is "analog" or "compass" ? Math.Min(w,h)/2 :
                Math.Clamp((style=="classic"?2:draft.I("radius",14))*scale,0,Math.Min(w,h)/2);
            var art=WidgetArt(type,WidgetGlyph(type),draft);
            var frame=new Border{Width=w,Height=h,Padding=new(3),CornerRadius=new(radius),
                Background=Brush(background,(byte)alpha),
                BorderBrush=Brush(draft.S("accent",ink)),BorderThickness=new(draft.B("border")||style is "glass" or "outline"?1:0),
                Opacity=Math.Clamp(draft.I("opacity",100),12,100)/100d,Child=new Viewbox{Child=art,Stretch=Stretch.Uniform,IsHitTestVisible=false}};
            var center=new Grid();center.Children.Add(frame);
            frame.HorizontalAlignment=HorizontalAlignment.Center;frame.VerticalAlignment=VerticalAlignment.Center;
            plate.Child=center;
            previewName.Text=draft.S("name",WidgetDesignName(type));
        }
        void RedrawIfChanged()
        {
            var signature=draft.ToJsonString();
            if(signature==last)return;
            last=signature;
            try{Paint();}
            catch(Exception e){
                Program.Log("Installed widget preview "+e.Message);
                plate.Child=Hint(L("Preview unavailable","المعاينة غير متاحة"));
            }
        }
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(280)};
        int unchanged=0;
        timer.Tick+=(_,_)=>{
            if(closed||!plate.IsLoaded){timer.Stop();return;}
            var before=last;RedrawIfChanged();
            unchanged=before==last?Math.Min(6,unchanged+1):0;
            // Idle drafts need no frequent reserialization. Return to the
            // responsive preview cadence as soon as a changed draft is observed.
            timer.Interval=TimeSpan.FromMilliseconds(unchanged>=4?850:280);
        };
        plate.Loaded+=(_,_)=>{unchanged=0;timer.Interval=TimeSpan.FromMilliseconds(280);RedrawIfChanged();timer.Start();};
        plate.Unloaded+=(_,_)=>timer.Stop();
        RedrawIfChanged();
    }
}
