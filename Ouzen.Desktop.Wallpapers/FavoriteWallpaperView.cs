namespace Ouzen;
internal sealed partial class MainWindow
{
    async Task FavoriteWallpaperCollections()
    {
        var existing=db.Load(FavoriteWallpaperLogic.Kind);
        var form=Stack(10);
        form.Children.Add(Hint(L("Named local backups remember favorite paths only. They do not copy media or change the selected wallpaper. Restore adds matching favorites without removing others.","تحفظ النسخ المحلية المسماة مسارات المفضلة فقط. لا تنسخ الوسائط ولا تغيّر الخلفية المختارة. تضيف الاستعادة المفضلات المطابقة دون إزالة الأخرى.")));
        var name=Field(form,L("New collection name","اسم المجموعة الجديدة"));
        name.MaxLength=FavoriteWallpaperLogic.MaxName;
        var favoriteCount=vm.Walls.Count(w=>w.Star);
        form.Children.Add(Hint(L($"{favoriteCount} favorites · {existing.Count}/{FavoriteWallpaperLogic.MaxCollections} collections",$"{favoriteCount} مفضلة · {existing.Count}/{FavoriteWallpaperLogic.MaxCollections} مجموعة")));
        var entries=existing.Where(x=>FavoriteWallpaperLogic.Read(x.Value).Length>0).ToArray();
        var choose=Select(form,L("Restore a saved collection","استعادة مجموعة محفوظة"),
            entries.Select(x=>x.Key).Prepend(L("Save a new collection","حفظ مجموعة جديدة")).ToArray(),0);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(choose,"Ouzen.Wallpaper.FavoriteCollections.Choice");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(name,"Ouzen.Wallpaper.FavoriteCollections.Name");
        var delete=Toggle(form,L("Remove the selected saved collection instead","حذف المجموعة المحفوظة المحددة بدلًا من استعادتها"),false);
        if(!await Dialog(L("Favorite wallpaper collections","مجموعات الخلفيات المفضلة"),form,L("Continue","متابعة")))return;
        if(choose.SelectedIndex<=0){
            if(delete.IsOn)throw new InvalidDataException(L("Select a saved collection to remove.","اختر مجموعة محفوظة لحذفها."));
            string title=name.Text.Trim();
            if(!FavoriteWallpaperLogic.ValidName(title)||existing.Count>=FavoriteWallpaperLogic.MaxCollections||
               favoriteCount<1||favoriteCount>FavoriteWallpaperLogic.MaxPaths)
                throw new InvalidDataException(L("Enter a name, 1–256 favorites, and leave room for one of 32 collections.","أدخل اسمًا، وحدد من 1 إلى 256 مفضلة، واترك مساحة لمجموعة من 32 مجموعة."));
            var snapshot=FavoriteWallpaperLogic.Snapshot(vm.Walls.Where(w=>w.Star).Select(w=>w.Path));
            if(!db.SaveUnique(FavoriteWallpaperLogic.Kind,title,snapshot))
                throw new InvalidDataException(L("A collection with that name exists.","توجد مجموعة بهذا الاسم."));
            Warn(L("Favorite collection saved locally.","حُفظت مجموعة المفضلة محليًا."),true);
            return;
        }
        if(choose.SelectedIndex>entries.Length)throw new InvalidDataException();
        var selected=entries[choose.SelectedIndex-1];
        if(delete.IsOn){
            if(await Confirm(L($"Remove saved collection {selected.Key}? Current favorites and files are unchanged.",$"حذف المجموعة المحفوظة {selected.Key}؟ تبقى المفضلة الحالية والملفات دون تغيير."))){
                db.DeleteFavoriteCollection(selected.Key);
                Warn(L("Saved collection removed.","تم حذف المجموعة المحفوظة."),true);
            }
            return;
        }
        var paths=FavoriteWallpaperLogic.Read(selected.Value);
        var matches=FavoriteWallpaperLogic.Matched(paths,vm.Walls.Select(w=>w.Path));
        if(!await Confirm(L($"Add {matches.Length} matching favorites from {selected.Key}? {paths.Length-matches.Length} are no longer in the library. Existing favorites stay.",$"إضافة {matches.Length} مفضلة مطابقة من {selected.Key}؟ {paths.Length-matches.Length} لم تعد في المكتبة. تبقى المفضلة الحالية.")))return;
        db.MergeWallpaperFavorites(matches);
        Draw();
        Warn(L($"Restored {matches.Length} matching favorite references.",$"استُعيدت {matches.Length} من مراجع المفضلة المطابقة."),true);
    }
}
