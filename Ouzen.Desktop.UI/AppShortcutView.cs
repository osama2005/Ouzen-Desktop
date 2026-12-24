using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Windows.System;
namespace Ouzen;

internal sealed partial class MainWindow
{
    readonly List<KeyboardAccelerator> configurableAccelerators=new();
    string shortcutSignature="";
    void SyncAppShortcuts()
    {
        if(closed)return;
        var config=AppShortcutLogic.Load(S,out _);
        string signature=string.Join("|",AppShortcutLogic.Actions.Select(a=>config[a.Id]));
        if(signature==shortcutSignature&&configurableAccelerators.Count>0)return;
        shortcutSignature=signature;
        foreach(var accelerator in configurableAccelerators)root.KeyboardAccelerators.Remove(accelerator);
        configurableAccelerators.Clear();
        foreach(var pair in config)
        {
            if(pair.Value.Length==0)continue;
            var id=pair.Key;
            string[] tokens=pair.Value.Split('+');
            var modifiers=VirtualKeyModifiers.None;
            foreach(var token in tokens[..^1])
                modifiers|=token switch{"Ctrl"=>VirtualKeyModifiers.Control,"Alt"=>VirtualKeyModifiers.Menu,"Shift"=>VirtualKeyModifiers.Shift,_=>VirtualKeyModifiers.None};
            if(!Enum.TryParse<VirtualKey>(tokens[^1],out var key))continue;
            var accelerator=new KeyboardAccelerator{Key=key,Modifiers=modifiers};
            accelerator.Invoked+=(_,e)=>
            {
                if(modal||busy||!ready||closed||!root.IsLoaded)return;
                if(InvokeShortcut(id))e.Handled=true;
            };
            root.KeyboardAccelerators.Add(accelerator);
            configurableAccelerators.Add(accelerator);
        }
    }
    bool InvokeShortcut(string id)
    {
        void Cycle(int step)
        {
            var pages=Program.Pages.Where(p=>p!="about").ToArray();
            int current=Array.IndexOf(pages,vm.Page);
            Go(pages[(Math.Max(0,current)+step+pages.Length)%pages.Length]);
        }
        switch(id)
        {
            case "search":if(vm.Page=="settings"){FocusSettingsSearch();return true;}search.Focus(FocusState.Keyboard);search.SelectAll();return true;
            case "quick":_=OpenQuickSearch();return true;
            case "next":Cycle(1);return true;
            case "previous":Cycle(-1);return true;
            case "back":GoBack();return true;
            case "refresh":if(vm.Page=="files")_=ReloadFilePanes();else Run(Refresh);return true;
            case "open":if(vm.Page=="files")_=ChooseFileFolder(activeFilePane);else Run(async()=>await AddFiles((await Pick(true,Extensions)).Select(item=>item.Path)));return true;
            default:
                if(!id.StartsWith("settings.",StringComparison.Ordinal)||!AppShortcutLogic.Actions.Any(a=>a.Id==id))return false;
                Go("settings");if(vm.Page=="settings"){tab=id["settings.".Length..];JumpTop();return true;}return false;
        }
    }
    void ShortcutSettings(StackPanel p)
    {
        var current=AppShortcutLogic.Load(S,out bool rejected);
        if(rejected)p.Children.Add(Hint(L("Invalid saved shortcut map; built-in defaults are used. Save a valid map to repair it.","خريطة الاختصارات المحفوظة غير صالحة؛ تُستخدم الاختصارات الافتراضية. احفظ خريطة صالحة لإصلاحها.")));
        p.Children.Add(Hint(L("These shortcuts work only while the Ouzen window is focused. Choose a listed key combination or Disabled. A combination cannot be assigned twice; Windows and system-wide shortcuts are unchanged.","تعمل الاختصارات فقط عندما تكون نافذة أوزن نشطة. اختر مجموعة مفاتيح من القائمة أو معطّل. لا يجوز ربط المجموعة بأكثر من أمر؛ تبقى اختصارات ويندوز العامة دون تغيير.")));
        var choices=new Dictionary<string,ComboBox>(StringComparer.Ordinal);
        var labels=AppShortcutLogic.Chords.Select(c=>c.Length==0?L("Disabled","معطّل"):c).ToArray();
        foreach(var action in AppShortcutLogic.Actions)
        {
            var combo=Select(p,L(action.En,action.Ar),labels,Array.IndexOf(AppShortcutLogic.Chords,current[action.Id]));
            AutomationProperties.SetAutomationId(combo,"Ouzen.AppShortcuts."+action.Id);
            choices[action.Id]=combo;
        }
        async Task SaveMap(Dictionary<string,string> map)
        {
            if(!AppShortcutLogic.Validate(map,out var conflict))
                throw new InvalidDataException(conflict=="invalid"?L("Invalid shortcut selection.","اختيار اختصار غير صالح."):
                    L("This combination is assigned twice: ","تم تكرار مجموعة المفاتيح: ")+conflict);
            await vm.Read();var next=S.Copy();next[AppShortcutLogic.Key]=AppShortcutLogic.Store(map);await Save(next);
            Warn(L("Application shortcuts saved.","حُفظت اختصارات التطبيق."),true);
        }
        ButtonFull(p,L("Save keyboard shortcuts","حفظ اختصارات لوحة المفاتيح"),async()=>
        {
            var map=choices.ToDictionary(x=>x.Key,x=>AppShortcutLogic.Chords[Math.Clamp(x.Value.SelectedIndex,0,AppShortcutLogic.Chords.Length-1)],StringComparer.Ordinal);
            await SaveMap(map);
        },true);
        ButtonFull(p,L("Restore default shortcuts","استعادة الاختصارات الافتراضية"),async()=>
        {
            if(await Confirm(L("Restore Ouzen's built-in shortcut assignments?","استعادة تعيينات اختصارات أوزن الافتراضية؟")))await SaveMap(AppShortcutLogic.Defaults());
        });
    }
}
