namespace Ouzen;

internal sealed partial class MainWindow
{
    // Rules are stored in the dock draft until its normal Apply action.
    // Their controls are deliberately isolated from the Windows-taskbar
    // replacement options; Windows demands a stable main bottom bar.
    void AdaptiveDockOptions(StackPanel parent,Obj draft)
    {
        var section=Stack(8);
        section.Children.Add(Txt(L("Smart dock • per application","الشريط الذكي • حسب التطبيق"),17,true));
        section.Children.Add(Hint(L(
            "Choose local executable files. When a matching app is in the foreground, only the floating dock’s side, size and opacity change. The saved base appearance returns when you switch away. The main Windows taskbar replacement is not moved or faded.",
            "اختر ملفات تشغيل محلية. عند تفعيل تطبيق مطابق في المقدمة يتغير موقع الشريط العائم وحجم أيقوناته وشفافيته فقط. يعود مظهر الشريط الأساسي عند الانتقال إلى تطبيق آخر. لا يتغير موقع أو شفافية بديل شريط ويندوز الرئيسي.")));
        var editor=Stack(8);
        var toggle=Toggle(section,L("Use foreground application styles","مظهر حسب التطبيق النشط"),
            draft.B("adaptiveDock"),value=>{
                draft["adaptiveDock"]=value;
                editor.Visibility=value?Visibility.Visible:Visibility.Collapsed;
            });
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(toggle,"Ouzen.Dock.Adaptive.Enabled");
        editor.Visibility=draft.B("adaptiveDock")?Visibility.Visible:Visibility.Collapsed;
        section.Children.Add(editor);
        var list=Stack(8);
        editor.Children.Add(list);
        var rules=draft.A("adaptiveRules");
        bool ValidExe(string p)
        {
            // Native matching uses exact local paths, no filename guesses
            // and no attempts to resolve remote paths or run programs.
            return p.Length>=5&&p.Length<32000&&char.IsAsciiLetter(p[0])&&p[1]==':'&&p[2]=='\\'&&
                p.IndexOf(':',2)<0&&p.IndexOfAny(['\0','\r','\n','\t'])<0&&
                Path.GetExtension(p).Equals(".exe",StringComparison.OrdinalIgnoreCase);
        }
        void RenderRules()
        {
            list.Children.Clear();
            if(rules.Count==0)list.Children.Add(Hint(L("No rules added. The normal dock appearance stays active.","لم تضف قواعد بعد. سيبقى مظهر الشريط العادي.")));
            if(rules.Count>12)
            {
                list.Children.Add(Hint(L("At most 12 rules are supported. Remove extra rules before applying.","يمكن حفظ 12 قاعدة كحد أقصى. احذف القواعد الزائدة قبل التطبيق.")));
            }
            for(int i=0;i<rules.Count&&i<24;i++)
            {
                if(rules[i] is not Obj rule)
                {
                    var n=i;
                    list.Children.Add(Act(L("Remove invalid rule","إزالة قاعدة غير صالحة"),()=>{rules.RemoveAt(n);RenderRules();}));
                    continue;
                }
                var card=Stack(8);
                string path=rule.S("app");
                string title=ValidExe(path)?Path.GetFileName(path):L("Invalid executable","ملف تشغيل غير صالح");
                var name=Stack(2);
                name.Children.Add(Txt(title,16,true));
                name.Children.Add(Hint(path));
                var remove=Act(L("Remove","إزالة"),()=>{
                    rules.Remove(rule);RenderRules();
                });
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(remove,"Ouzen.Dock.Adaptive.Remove."+i);
                card.Children.Add(Pair(name,remove));
                var enabled=Toggle(card,L("Enable this rule","تفعيل هذه القاعدة"),rule.B("enabled",true),v=>rule["enabled"]=v);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(enabled,"Ouzen.Dock.Adaptive.Rule."+i);
                var preview=GridPreview();
                void UpdatePreview(){
                    var side=rule.S("side",draft.S("side","bottom"));
                    var vertical=side is "left" or "right";
                    var dim=12+Math.Clamp(rule.I("icon",draft.I("icon",38)),16,128)*.2;
                    var stage=new Grid {Height=132,CornerRadius=new(12),Background=Brush(surface),
                        FlowDirection=FlowDirection.LeftToRight};
                    var rail=Row(4);
                    if(vertical)rail.Orientation=Orientation.Vertical;
                    foreach(var tone in new[]{accent,"#75A9F7","#43C6A3"})
                        rail.Children.Add(new Border{Width=dim,Height=dim,CornerRadius=new(5),Background=Brush(tone)});
                    var plate=new Border{Child=rail,Padding=new Thickness(6),Margin=new Thickness(8),
                        CornerRadius=new(12),Background=Brush(draft.S("bg","#20242E")),
                        Opacity=Math.Clamp(rule.I("opacity",draft.I("opacity",98)),12,100)/100d,
                        HorizontalAlignment=side=="left"?HorizontalAlignment.Left:side=="right"?HorizontalAlignment.Right:HorizontalAlignment.Center,
                        VerticalAlignment=side=="top"?VerticalAlignment.Top:side=="bottom"?VerticalAlignment.Bottom:VerticalAlignment.Center};
                    var scaled=new Viewbox{Child=plate,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
                        HorizontalAlignment=plate.HorizontalAlignment,VerticalAlignment=plate.VerticalAlignment,MaxHeight=132};
                    stage.Children.Add(scaled);preview.Children.Clear();preview.Children.Add(stage);
                }
                string[] sides=["bottom","top","left","right"];
                var place=Select(card,L("Dock position","موقع الشريط"),
                    Ar?["أسفل","أعلى","يسار","يمين"]:["Bottom","Top","Left","Right"],
                    Array.IndexOf(sides,rule.S("side",draft.S("side","bottom"))),
                    j=>{rule["side"]=sides[j];UpdatePreview();});
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(place,"Ouzen.Dock.Adaptive.Side."+i);
                var size=RangeControl(card,L("Icon size","حجم الأيقونات"),rule,"icon",
                    draft.I("icon",38),16,128," px",_=>UpdatePreview());
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(size,"Ouzen.Dock.Adaptive.Size."+i);
                var opacity=RangeControl(card,L("Opacity","نسبة الظهور"),rule,"opacity",
                    draft.I("opacity",98),12,100,"%",_=>UpdatePreview());
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(opacity,"Ouzen.Dock.Adaptive.Opacity."+i);
                card.Children.Add(preview);
                UpdatePreview();list.Children.Add(Box(card,12));
            }
        }
        // A rule preview uses the normal dock renderer with a temporary
        // draft copy. It never moves the active desktop dock until Apply.
        Grid GridPreview()=>new(){Margin=new Thickness(0,4,0,0)};
        var add=Btn(L("Add an executable rule","إضافة قاعدة لملف تشغيل"),async()=>{
            if(rules.Count>=12)
            {
                await Dialog(L("Rule limit","حد القواعد"),Hint(L("You can add up to 12 application rules.","يمكنك إضافة 12 قاعدة تطبيق.")),L("OK","حسنًا"));
                return;
            }
            var file=(await Pick(false,".exe")).FirstOrDefault();
            if(file==null)return;
            var path=file.Path;
            if(!ValidExe(path))
            {
                await Dialog(L("Invalid path","مسار غير صالح"),Hint(L("Choose a local .exe file on a drive.","اختر ملف .exe محليًا على قرص.")),L("OK","حسنًا"));
                return;
            }
            if(rules.OfType<Obj>().Any(r=>r.S("app").Equals(path,StringComparison.OrdinalIgnoreCase)))
            {
                await Dialog(L("Rule already exists","القاعدة موجودة مسبقًا"),Hint(L("Edit the existing rule instead.","عدّل القاعدة الموجودة.")),L("OK","حسنًا"));
                return;
            }
            rules.Add(new Obj {{"app",path},{"enabled",true},{"side",draft.S("side","bottom")},
                {"icon",draft.I("icon",38)},{"opacity",draft.I("opacity",98)}});
            RenderRules();
        },false,"\uE710");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(add,"Ouzen.Dock.Adaptive.Add");
        editor.Children.Add(add);
        RenderRules();parent.Children.Add(section);
    }
}
