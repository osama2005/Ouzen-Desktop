using Microsoft.UI.Xaml.Automation;
namespace Ouzen;

internal sealed partial class MainWindow
{
    string? selectedAppearancePreset;
    async Task<string?> PresetNameDialog(string caption,string initial="")
    {
        var content=Stack();
        var name=Field(content,caption,initial);
        name.MaxLength=AppearancePresetLogic.MaximumNameLength;
        AutomationProperties.SetName(name,caption);
        AutomationProperties.SetAutomationId(name,"Ouzen.Appearance.Preset.Name");
        return await Dialog(caption,content,L("Save","حفظ")) && !string.IsNullOrWhiteSpace(name.Text)?name.Text.Trim():null;
    }
    void AppearancePresetsPanel(StackPanel panel)
    {
        var kind=AppearancePresetLogic.Kind;
        var saved=db.Load(kind);
        var names=saved.Keys.Where(n=>AppearancePresetLogic.ValidName(n)==n)
            .OrderBy(n=>n,StringComparer.CurrentCultureIgnoreCase).Take(AppearancePresetLogic.MaximumPresets).ToArray();
        if(selectedAppearancePreset!=null&&!names.Contains(selectedAppearancePreset,StringComparer.Ordinal))
            selectedAppearancePreset=null;
        panel.Children.Add(Txt(L("Named appearance presets","مظاهر محفوظة بالاسم"),17,true));
        panel.Children.Add(Hint(L("Create a preset from the current preview, or load one into the preview. Only appearance is stored in this local library. Apply is still required to change live settings; Cancel leaves saved settings unchanged.",
            "احفظ المعاينة الحالية باسم تختاره، أو حمّل مظهرًا سابقًا إلى المعاينة. تُحفظ خيارات المظهر فقط محليًا. يجب الاعتماد لتغيير إعدادات التطبيق، والإلغاء يُبقي إعداداتك المحفوظة كما هي.")));
        var list=names.Prepend(L("Choose a saved appearance","اختر مظهرًا محفوظًا")).ToArray();
        var selector=Select(panel,"",list,Array.IndexOf(names,selectedAppearancePreset)+1);
        AutomationProperties.SetName(selector,L("Saved appearance presets","المظاهر المحفوظة"));
        AutomationProperties.SetAutomationId(selector,"Ouzen.Appearance.Preset.Selector");

        string? Selection()=>selector.SelectedIndex>0&&selector.SelectedIndex<=names.Length?names[selector.SelectedIndex-1]:null;
        void RefreshSelection()
        {
            selectedAppearancePreset=Selection();
        }
        async Task Create()
        {
            if(appearanceDraft==null||appearanceCommitting)return;
            if(appearanceHexInput!=null&&!ValidColor(appearanceHexInput)){Warn(L("Enter a valid accent color before saving an appearance.","أدخل لون تمييز صالحًا قبل حفظ المظهر."));return;}
            // Capture exact current draft before opening the naming dialog. Only
            // presentation state is copied; no widget/clipboard/focus/schedule.
            var record=AppearancePresetLogic.Capture(appearanceDraft);
            if(record==null){Warn(L("The current appearance has an invalid setting; review the appearance choices before saving.","في المظهر الحالي إعداد غير صالح؛ راجع اختيارات المظهر قبل الحفظ."));return;}
            var raw=await PresetNameDialog(L("Name this appearance","اسم المظهر الجديد"));
            if(raw==null)return;
            string? name=AppearancePresetLogic.ValidName(raw);
            var current=db.Load(kind);
            if(name==null||!AppearancePresetLogic.NameAvailable(current.Keys,name))
            {Warn(L("Choose an unused name, up to 48 visible characters.","اختر اسمًا غير مستخدم وبحد أقصى ٤٨ حرفًا ظاهرًا."));return;}
            if(current.Count>=AppearancePresetLogic.MaximumPresets)
            {Warn(L("The library is limited to 24 appearances. Delete one first.","الحد الأقصى ٢٤ مظهرًا محفوظًا. احذف أحدها أولًا."));return;}
            if(!AppearancePresetStore.Create(db,name,record))
            {Warn(L("The appearance could not be saved; choose another name or free a slot.","تعذّر حفظ المظهر؛ اختر اسمًا مختلفًا أو حرّر مكانًا."));return;}
            selectedAppearancePreset=name;Draw();
            Warn(L("Appearance saved by name. Apply the preview separately if desired.","حُفظ المظهر باسم. اعتمد المعاينة بشكل منفصل إذا أردت."),true);
        }
        void Stage()
        {
            if(appearanceDraft==null||appearanceCommitting)return;
            var selected=Selection();
            if(selected==null||!db.Load(kind).TryGetValue(selected,out var stored)||AppearancePresetLogic.Read(stored) is not Obj values)
            {Warn(L("This saved appearance is unavailable or invalid.","هذا المظهر المحفوظ غير متاح أو غير صالح."));return;}
            // Replacement is strictly within appearanceDraft. Apply is the sole
            // path to engine state, and the existing baseline remains intact.
            appearanceDraft=values;
            appearanceHexInput=values.S("accent","#287EFF");
            selectedAppearancePreset=selected;
            if(values.ToJsonString()==renderedAppearanceSignature)Draw();
            else QueueAppearancePreview();
        }
        async Task Rename()
        {
            var old=Selection();
            if(old==null||!db.Load(kind).TryGetValue(old,out var before))return;
            var raw=await PresetNameDialog(L("Rename saved appearance","إعادة تسمية المظهر المحفوظ"),old);
            if(raw==null)return;
            var name=AppearancePresetLogic.ValidName(raw);
            var current=db.Load(kind);
            if(name==null||!AppearancePresetLogic.NameAvailable(current.Keys,name,old))
            {Warn(L("Choose an unused name, up to 48 visible characters.","اختر اسمًا غير مستخدم وبحد أقصى ٤٨ حرفًا ظاهرًا."));return;}
            if(name==old)return;
            if(!current.TryGetValue(old,out var latest)||!Node.DeepEquals(before,latest))
            {Warn(L("The saved appearance changed. Select it again.","تغيّر المظهر المحفوظ. اختره مجددًا."));return;}
            if(!AppearancePresetStore.Rename(db,old,name,before))
            {Warn(L("Renaming was not confirmed.","لم يتم تأكيد إعادة التسمية."));return;}
            selectedAppearancePreset=name;Draw();
            Warn(L("Saved appearance renamed. Current preview is unchanged.","أُعيدت تسمية المظهر المحفوظ، ولم تتغيّر المعاينة الحالية."),true);
        }
        async Task Delete()
        {
            var name=Selection();
            if(name==null||!db.Load(kind).TryGetValue(name,out var before))return;
            if(!await Confirm(L("Delete this named appearance? Current applied settings and preview will not change: ","حذف هذا المظهر المحفوظ؟ لن تتغيّر الإعدادات المعتمدة أو المعاينة الحالية: ")+name))return;
            if(!db.Load(kind).TryGetValue(name,out var latest)||!Node.DeepEquals(before,latest))
            {Warn(L("The saved appearance changed. Select it again.","تغيّر المظهر المحفوظ. اختره مجددًا."));return;}
            if(!AppearancePresetStore.Delete(db,name,before)){Warn(L("Deletion was not confirmed.","لم يتم تأكيد الحذف."));return;}
            selectedAppearancePreset=null;Draw();
            Warn(L("Named appearance deleted. Current settings and preview are unchanged.","حُذف المظهر المحفوظ، ولم تتغيّر إعداداتك أو معاينتك."),true);
        }
        var create=Btn(L("Save preview as…","حفظ المعاينة باسم…"),Create,true,"\uE74E");
        var stage=Act(L("Load into preview","تحميل إلى المعاينة"),Stage,false,"\uE8B5");
        var rename=Btn(L("Rename","إعادة تسمية"),Rename);
        var delete=Btn(L("Delete preset","حذف المظهر"),Delete);
        AutomationProperties.SetAutomationId(create,"Ouzen.Appearance.Preset.Create");
        AutomationProperties.SetAutomationId(stage,"Ouzen.Appearance.Preset.Stage");
        AutomationProperties.SetAutomationId(rename,"Ouzen.Appearance.Preset.Rename");
        AutomationProperties.SetAutomationId(delete,"Ouzen.Appearance.Preset.Delete");
        void Enable()
        {
            RefreshSelection();
            rename.IsEnabled=delete.IsEnabled=selectedAppearancePreset!=null;
            stage.IsEnabled=selectedAppearancePreset!=null&&saved.TryGetValue(selectedAppearancePreset,out var record)&&AppearancePresetLogic.Read(record)!=null;
        }
        selector.SelectionChanged+=(_,_)=>Enable();Enable();
        foreach(var button in new[]{create,stage,rename,delete})button.HorizontalAlignment=HorizontalAlignment.Stretch;
        panel.Children.Add(Across(new UIElement[]{create,stage},2,6));
        panel.Children.Add(Across(new UIElement[]{rename,delete},2,6));
        Line(panel);
    }
}
