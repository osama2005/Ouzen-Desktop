namespace Ouzen;

internal sealed partial class MainWindow
{
    async Task AddNamedGroup(string name,string icon)
    {
        string id=Access.Id();
        int n=S.A("groups").Count;
        selectedId=id;
        var v=new Obj{{"name",name},{"type","group"},{"id",id},{"symbol",icon},{"enabled",true},
            {"x",36+(n%3)*320},{"y",44+(n/3%3)*266},{"width",295},{"height",232},
            {"opacity",88},{"items",new Arr()}};
        await Mutate(a=>a.Add(v));
    }
    void GroupView(Obj? active)
    {
        var tiles=new List<UIElement>();
        string[] icons=["\uE7FC","\uECA5","\uE821","\uEB9F","\uE8A5","\uE8A7"];
        string[] colors=["#BB92F3","#3AA2FF","#F1BD52","#3CD2AF","#78B6FF","#C1CADF"];
        string[] names=Ar?["الألعاب","البرامج","المشاريع","الصور","المستندات","الاختصارات"]:["Games","Programs","Projects","Pictures","Documents","Shortcuts"];
        if(active==null)
        {
            items.Children.Add(Hint(L("Create a group from a preset, or start with a new name.","اختر اسمًا مقترحًا لإنشاء مجموعة فارغة أو أنشئ مجموعة باسمك.")));
            for(int i=0;i<names.Length;i++)
            {
                string name=names[i],glyph=icons[i];
                if(!name.Contains(vm.Query,StringComparison.CurrentCultureIgnoreCase))continue;
                var shell=Stack(14);
                shell.Margin=new Thickness(3,14,3,14);
                shell.Children.Add(Symbol(glyph,37,colors[i]));
                shell.Children.Add(CenterLabel(name,17,true));
                shell.Children.Add(CenterLabel(L("+ Create group","+ إنشاء مجموعة"),13,false,muted));
                tiles.Add(Tile(name,shell,()=>Run(()=>AddNamedGroup(name,glyph))));
            }
        }
        else
        {
            EditPanel(active,false,false);
            foreach(var group in S.A("groups").OfType<Obj>())
            {
                var name=group.S("name");
                var files=group.A("items");
                if(!name.Contains(vm.Query,StringComparison.CurrentCultureIgnoreCase)&&!files.Any(x=>x!=null&&x.ToString().Contains(vm.Query,StringComparison.CurrentCultureIgnoreCase)))continue;
                var col=Stack(14);
                var icon=group.S("symbol","\uE8B7");
                col.Children.Add(Pair(Txt(name,16,true),Symbol(icon,18,accent)));
                var strip=Row(12);
                strip.HorizontalAlignment=HorizontalAlignment.Center;
                foreach(var f in files.Take(4))if(f!=null)strip.Children.Add(ItemIcon(f.ToString(),36));
                if(files.Count==0)strip.Children.Add(Symbol(icon,36,muted));
                col.Children.Add(new Viewbox{Child=strip,Height=42,MaxWidth=185});
                col.Children.Add(CenterLabel(group.B("enabled",true)?L($"{files.Count} items",$"{files.Count} عنصر"):L("Hidden","مخفية"),13,false,muted));
                tiles.Add(Tile(name,col,()=>{selectedId=group.S("id");Draw();},group.S("id")==selectedId,14));
            }
        }
        if(tiles.Count>0)items.Children.Add(Across(tiles,WidthAvailable>680?3:2,15));
        else items.Children.Add(Hint(L("No matching groups.","لا توجد مجموعات مطابقة.")));
        if(active!=null)Links(active,false);
        var panel=Section(L("Desktop options","خيارات سطح المكتب"));
        Toggle(panel,L("Hide desktop icons","إخفاء أيقونات سطح المكتب"),S.B("hideIcons"),v=>Run(async()=>{S["hideIcons"]=v;await Save();}));
        Layouts();
    }
}
