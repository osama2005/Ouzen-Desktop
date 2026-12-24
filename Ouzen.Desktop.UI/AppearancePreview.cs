using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;

namespace Ouzen;

internal sealed partial class MainWindow
{
    // Only local workspace choices are staged; widgets have independent
    // appearance. The native dock motion choice is staged for Apply only.
    internal static readonly string[] AppearanceKeys = AppearancePresetLogic.Keys.ToArray();
    const string AppearanceUndoKey="workspaceAppearanceUndo";
    Obj? appearanceDraft,appearanceBaseline;
    string? appearanceHexInput;
    string? renderedAppearanceSignature;
    DispatcherTimer? appearanceTimer;
    bool appearanceCommitting;

    Obj AppearanceStyle => appearanceDraft ?? timedAppearanceStyle ?? S;
    bool OnAppearancePage => vm.Page=="settings" && tab=="appearance";
    bool AppearanceDirty => appearanceDraft!=null && appearanceBaseline!=null &&
        ChangedAppearanceKeys(appearanceBaseline,appearanceDraft).Length!=0;

    // Exact presence matters: reverting a missing preference restores its
    // default instead of inventing an explicit value.
    internal static Obj CopyAppearance(Obj state,IEnumerable<string>? keys=null)
    {
        var copy=new Obj();
        foreach(var key in keys??AppearanceKeys)
            if(state.ContainsKey(key))copy[key]=state[key]?.DeepClone();
        return copy;
    }
    internal static string[] ChangedAppearanceKeys(Obj before,Obj after) =>
        AppearanceKeys.Where(key=>before.ContainsKey(key)!=after.ContainsKey(key) ||
            !Node.DeepEquals(before[key],after[key])).ToArray();

    // Merge only keys changed by this specific interaction, on top of the
    // latest state returned by the engine. The Undo record is bounded to those
    // styling keys, so reverting cannot touch widgets, groups or other prefs.
    internal static Obj MergeAppearance(Obj latest,Obj selected,IEnumerable<string> keys)
    {
        var authorized=keys.Where(x=>AppearanceKeys.Contains(x,StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal).ToArray();
        var next=latest.Copy();
        foreach(var key in authorized)
        {
            if(selected.ContainsKey(key))next[key]=selected[key]?.DeepClone();
            else next.Remove(key);
        }
        if(authorized.Length>0)
        {
            var list=new Arr();
            foreach(var key in authorized)list.Add(key);
            next[AppearanceUndoKey]=new Obj{{"keys",list},{"values",CopyAppearance(latest,authorized)}};
        }
        return next;
    }
    internal static (string[] Keys,Obj Values)? PreviousAppearance(Obj state)
    {
        if(state[AppearanceUndoKey] is not Obj record || record["keys"] is not Arr keys ||
            record["values"] is not Obj values || keys.Count==0 || keys.Count>AppearanceKeys.Length)
            return null;
        var names=keys.Select(x=>x?.ToString()??"").ToArray();
        if(names.Distinct(StringComparer.Ordinal).Count()!=names.Length ||
            names.Any(k=>!AppearanceKeys.Contains(k,StringComparer.Ordinal)) ||
            values.Any(pair=>!names.Contains(pair.Key,StringComparer.Ordinal) ||
                 pair.Value!=null && (pair.Value is not System.Text.Json.Nodes.JsonValue || pair.Value.ToString().Length>128)))return null;
        return (names,values);
    }

    void MaintainAppearanceSession()
    {
        if(!OnAppearancePage)
        {
            ClearAppearanceSession();
            return;
        }
        if(appearanceDraft==null)
        {
            appearanceBaseline=CopyAppearance(S);
            appearanceDraft=appearanceBaseline.Copy();
            appearanceHexInput=appearanceDraft.S("accent","#287EFF");
        }
        // Mark the exact snapshot represented by this Draw, allowing focus
        // loss/capture-loss from our own redraw to be harmless.
        renderedAppearanceSignature=appearanceDraft.ToJsonString();
    }
    void ClearAppearanceSession()
    {
        appearanceTimer?.Stop();
        appearanceDraft=appearanceBaseline=null;
        appearanceHexInput=null;
        renderedAppearanceSignature=null;
    }

    void QueueAppearancePreview()
    {
        if(rendering || closed || appearanceCommitting || !OnAppearancePage || appearanceDraft==null ||
            appearanceDraft.ToJsonString()==renderedAppearanceSignature)return;
        if(appearanceTimer==null)
        {
            appearanceTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(165)};
            appearanceTimer.Tick+=(_,_)=>
            {
                appearanceTimer.Stop();
                RedrawAppearancePreview();
            };
            Closed+=(_,_)=>appearanceTimer.Stop();
        }
        appearanceTimer.Stop();
        appearanceTimer.Start();
    }
    static IEnumerable<T> AppearanceDescendants<T>(DependencyObject node) where T:DependencyObject
    {
        if(node is T match)yield return match;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            foreach(var child in AppearanceDescendants<T>(VisualTreeHelper.GetChild(node,i)))yield return child;
    }
    void RedrawAppearancePreview()
    {
        if(closed || !OnAppearancePage || appearanceCommitting || appearanceDraft==null ||
            appearanceDraft.ToJsonString()==renderedAppearanceSignature)return;
        var vertical=scroll.VerticalOffset;
        var focus=FocusManager.GetFocusedElement(root.XamlRoot) as FrameworkElement;
        var id=focus==null?"":AutomationProperties.GetAutomationId(focus);
        int caret=focus is TextBox edit?edit.SelectionStart:-1;
        int selection=focus is TextBox selected?selected.SelectionLength:0;
        Draw();
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,()=>
        {
            if(closed||!OnAppearancePage||appearanceDraft==null)return;
            if(id.Length>0)
            {
                var target=AppearanceDescendants<Control>(root)
                    .FirstOrDefault(c=>AutomationProperties.GetAutomationId(c)==id);
                target?.Focus(FocusState.Programmatic);
                if(target is TextBox field && caret>=0)
                {
                    int start=Math.Clamp(caret,0,field.Text.Length);
                    field.Select(start,Math.Clamp(selection,0,field.Text.Length-start));
                }
            }
            scroll.ChangeView(null,Math.Min(vertical,scroll.ScrollableHeight),null,true);
        });
    }

    void CancelAppearancePreview()
    {
        if(appearanceCommitting)return;
        ClearAppearanceSession();
        Draw();
        Warn(L("Preview cancelled. Saved appearance restored.","ألغيت المعاينة، وعاد المظهر المحفوظ."),true);
    }

    async Task ApplyAppearanceAsync()
    {
        if(appearanceDraft==null || appearanceBaseline==null)return;
        if(appearanceHexInput!=null&&!ValidColor(appearanceHexInput))
        {
            Warn(L("Enter a six-digit hex color such as #E9FF53, or cancel the preview.","أدخل لونًا سداسيًا مثل #E9FF53، أو ألغِ المعاينة."));
            return;
        }
        var changed=ChangedAppearanceKeys(appearanceBaseline,appearanceDraft);
        if(changed.Length==0)
        {
            Warn(L("No appearance changes to apply.","لا توجد تغييرات في المظهر لاعتمادها."),true);
            return;
        }
        var selected=appearanceDraft.Copy();
        appearanceCommitting=true;
        appearanceTimer?.Stop();
        scroll.IsEnabled=false;
        try
        {
            // Re-read just before committing so new engine/widget/group
            // state is not replaced by a stale appearance-screen snapshot.
            await vm.Read();
            var next=MergeAppearance(S,selected,changed);
            await Save(next,false);
            ClearAppearanceSession();
            Draw();
            if(vm.Warning.Length==0)
                Warn(L("Appearance applied. Previous appearance is available to restore.","تم اعتماد المظهر. يمكنك استعادة المظهر السابق."),true);
        }
        finally
        {
            appearanceCommitting=false;
            scroll.IsEnabled=true;
        }
    }

    async Task RestorePreviousAppearanceAsync()
    {
        if(AppearanceDirty || appearanceCommitting)return;
        appearanceCommitting=true;
        appearanceTimer?.Stop();
        scroll.IsEnabled=false;
        try
        {
            await vm.Read();
            var previous=PreviousAppearance(S);
            if(previous==null)
            {
                Warn(L("No previously applied appearance to restore.","لا يوجد مظهر سابق محفوظ للاستعادة."));
                return;
            }
            var next=MergeAppearance(S,previous.Value.Values,previous.Value.Keys);
            await Save(next,false);
            ClearAppearanceSession();
            Draw();
            if(vm.Warning.Length==0)
                Warn(L("Previous appearance restored.","تمت استعادة المظهر السابق."),true);
        }
        finally
        {
            appearanceCommitting=false;
            scroll.IsEnabled=true;
        }
    }

    void AppearanceActions(StackPanel panel)
    {
        var state=AppearanceDirty?L("Preview · unsaved changes","معاينة · تغييرات غير محفوظة"):
            L("Live appearance preview","معاينة المظهر مباشرة");
        panel.Children.Add(Txt(state,18,true,AppearanceDirty?WorkspaceAccent:fg));
        panel.Children.Add(Hint(L("Try workspace styles here. Apply saves them; Cancel or leaving this page returns to the saved look. Widgets keep their own appearance; dock motion takes effect only on Apply.",
            "جرّب مظهر الواجهة هنا. اعتماد يحفظه؛ الإلغاء أو مغادرة الصفحة يعيد المظهر المحفوظ. مظهر الويدجت مستقل، وحركة الشريط تتغيّر عند الاعتماد فقط.")));
        var apply=Btn(L("Apply appearance","اعتماد المظهر"),ApplyAppearanceAsync,true,"\uE73E");
        AutomationProperties.SetAutomationId(apply,"Ouzen.Appearance.Apply");
        var cancel=Act(L("Cancel preview","إلغاء المعاينة"),CancelAppearancePreview,false,"\uE711");
        AutomationProperties.SetAutomationId(cancel,"Ouzen.Appearance.Cancel");
        var restore=Btn(L("Restore previous look","استعادة المظهر السابق"),RestorePreviousAppearanceAsync,false,"\uE7A7");
        restore.IsEnabled=!AppearanceDirty && PreviousAppearance(S)!=null;
        AutomationProperties.SetAutomationId(restore,"Ouzen.Appearance.Restore");
        apply.HorizontalAlignment=cancel.HorizontalAlignment=restore.HorizontalAlignment=HorizontalAlignment.Stretch;
        panel.Children.Add(Across(new UIElement[]{apply,cancel},2,8));
        panel.Children.Add(restore);
        Line(panel);
    }
}
