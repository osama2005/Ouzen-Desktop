using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Automation;
using Ouzen.Files;

namespace Ouzen;

internal sealed partial class MainWindow
{
    LocalFileManager.BatchRenamePlan? fileBatchUndo;
    Button? fileBatchUndoButton;

    async Task UndoFileBatchAsync()
    {
        if(fileBusy||modal||fileBatchUndo is not {} plan)return;
        if(!await Confirm(L($"Return these {plan.Items.Count} unchanged files to their previous names? Nothing will be overwritten.\n",
            $"إعادة أسماء هذه الملفات ({plan.Items.Count}) إلى ما كانت عليه؟ لن يُستبدل أي ملف.\n")+plan.Directory))return;
        await FileOperationAsync(async ct=>{
            await LocalFileManager.UndoBatchRenameAsync(plan,ct);
            fileBatchUndo=null;
            return L($"Batch rename undone ({plan.Items.Count} files).",$"تم التراجع عن إعادة التسمية الجماعية ({plan.Items.Count} ملفًا).");
        },false);
    }

    async Task OpenFileBatchRename(int index)
    {
        var current=FilePanes[index].Current;
        if(fileBusy||modal||closed||current.Loading||current.Listing is not {} listing)return;
        // Scope is always visible files in this exact folder. Never include any
        // hidden, filtered-out, unlisted file or a recursion into subfolders.
        var supported=listing.Entries.Where(e=>!e.Directory&&!e.Link&&e.Bytes is >=0 and <=LocalFileManager.BatchRenameFileBytes).ToArray();
        if(supported.Length==0){
            UpdateFileOperation(L("No eligible visible files for batch rename.","لا توجد ملفات ظاهرة مؤهلة لإعادة التسمية الجماعية."));
            return;
        }
        var form=Stack(10);
        form.Children.Add(Txt(L("Choose files and preview their new names","اختر الملفات وعاين أسماءها الجديدة"),16,true));
        form.Children.Add(Hint(listing.Path));
        form.Children.Add(Hint(L("Only checked local files in this view. Up to 64 files, 64 MiB each and 128 MiB total. Original extensions are kept.",
            "الملفات المحلية التي تحددها هنا فقط. حتى 64 ملفًا، 64 ميبيبايت للملف و128 ميبيبايت إجمالًا. تبقى الامتدادات الأصلية.")));
        if(listing.Limited)form.Children.Add(Hint(L("This view is limited. Filter the folder first to see other names.","هذه القائمة محدودة. صفِّ المجلد أولًا لإظهار الأسماء الأخرى.")));
        var rows=supported.Select(e=>new FileRow("\uE8A5",e.Name,FileEntryDetails(e),e)).ToArray();
        var list=new ListView{Height=128,SelectionMode=ListViewSelectionMode.Multiple,ItemsSource=rows,
            ItemTemplate=(DataTemplate)XamlReader.Load(FileRowXaml),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        AutomationProperties.SetAutomationId(list,"Ouzen.Files.BatchSelection");
        AutomationProperties.SetName(list,L("Choose files for batch rename","اختيار ملفات لإعادة التسمية الجماعية"));
        list.ContainerContentChanging+=(_,e)=>{
            if(e.ItemContainer is {} container&&e.Item is FileRow row)
                AutomationProperties.SetName(container,row.Name);
        };
        if(rows.FirstOrDefault(r=>r.Entry.Path==current.Selection?.Path) is {} selected)list.SelectedItems.Add(selected);
        form.Children.Add(list);
        var selectAll=FileButton(L("Select visible eligible files","تحديد الملفات الظاهرة المؤهلة"),()=>{});
        var clearSelection=FileButton(L("Clear selection","إلغاء التحديد"),()=>list.SelectedItems.Clear());
        AutomationProperties.SetAutomationId(selectAll,"Ouzen.Files.BatchSelectAll");
        AutomationProperties.SetAutomationId(clearSelection,"Ouzen.Files.BatchClear");
        selectAll.IsEnabled=rows.Length<=LocalFileManager.BatchRenameLimit&&rows.Sum(r=>r.Entry.Bytes??0)<=LocalFileManager.BatchRenameBytes;
        selectAll.Click+=(_,_)=>{list.SelectedItems.Clear();foreach(var row in rows)list.SelectedItems.Add(row);};
        form.Children.Add(Strip(selectAll,clearSelection));
        var fields=new Grid{ColumnSpacing=8,RowSpacing=6};
        fields.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        fields.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        fields.RowDefinitions.Add(new(){Height=GridLength.Auto});fields.RowDefinitions.Add(new(){Height=GridLength.Auto});
        TextBox Input(string title,string key,int row,int col)
        {
            var box=new TextBox{Header=title,MaxLength=255,HorizontalAlignment=HorizontalAlignment.Stretch};
            AutomationProperties.SetAutomationId(box,"Ouzen.Files.Batch"+key);
            AutomationProperties.SetName(box,title);
            Grid.SetRow(box,row);Grid.SetColumn(box,col);fields.Children.Add(box);
            return box;
        }
        var find=Input(L("Find (case sensitive)","بحث (مطابق لحالة الأحرف)"),"Find",0,0);
        var replace=Input(L("Replace with","استبدال بـ"),"Replace",0,1);
        var prefix=Input(L("Prefix","بادئة"),"Prefix",1,0);
        var suffix=Input(L("Suffix","لاحقة"),"Suffix",1,1);
        form.Children.Add(fields);
        var number=new CheckBox{Content=L("Append sequence (-001, -002…)","إضافة رقم تسلسلي (-001، -002…)")};
        AutomationProperties.SetAutomationId(number,"Ouzen.Files.BatchNumber");
        var start=new TextBox{Text="1",Header=L("Start number","رقم البداية"),MaxLength=6,Width=104,IsEnabled=false};
        AutomationProperties.SetAutomationId(start,"Ouzen.Files.BatchStart");
        form.Children.Add(Strip(number,start));
        var preview=new ListView{Height=128,SelectionMode=ListViewSelectionMode.None,
            HorizontalContentAlignment=HorizontalAlignment.Stretch,
            ItemTemplate=(DataTemplate)XamlReader.Load("""
                <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
                    <TextBlock Text="{Binding}" TextWrapping="Wrap" />
                </DataTemplate>
                """)};
        preview.ContainerContentChanging+=(_,e)=>{
            if(e.ItemContainer is {} container&&e.Item is string pair)
                AutomationProperties.SetName(container,pair);
        };
        AutomationProperties.SetAutomationId(preview,"Ouzen.Files.BatchPreviewRows");
        AutomationProperties.SetName(preview,L("Original and new file names","أسماء الملفات قبل وبعد"));
        var notice=Hint(L("Preview required. Existing names and duplicates are refused.","المعاينة مطلوبة. تُرفض الأسماء الموجودة مسبقًا والمكررة."));
        AutomationProperties.SetAutomationId(notice,"Ouzen.Files.BatchPreviewStatus");
        var previewButton=FileButton(L("Preview names","معاينة الأسماء"),()=>{},true,"\uE8A7");
        AutomationProperties.SetAutomationId(previewButton,"Ouzen.Files.BatchPreview");
        form.Children.Add(previewButton);form.Children.Add(notice);form.Children.Add(preview);
        form.Children.Add(Hint(L("No files change before Apply preview. Do not exit the application during the operation. Undo is available in this session for unchanged files.",
            "لن تتغير الملفات قبل تطبيق المعاينة. لا تغلق البرنامج أثناء التنفيذ. يمكن التراجع خلال الجلسة الحالية إذا لم تتغير الملفات.")));

        var dialog=new ContentDialog{
            XamlRoot=root.XamlRoot,Title=L("Batch rename","إعادة تسمية جماعية"),Background=Brush(surface),Foreground=Brush(fg),BorderBrush=Brush(border),
            Content=new ScrollViewer{Content=form,MaxHeight=Math.Max(180,root.ActualHeight-245),VerticalScrollBarVisibility=ScrollBarVisibility.Auto},
            PrimaryButtonText=L("Apply preview","تطبيق المعاينة"),CloseButtonText=L("Cancel","إلغاء"),
            IsPrimaryButtonEnabled=false,DefaultButton=ContentDialogButton.Close,FlowDirection=Reading,RequestedTheme=root.RequestedTheme};
        dialog.Opened+=(_,_)=>AnimatePopup(dialog.Content as FrameworkElement);
        LocalFileManager.BatchRenamePlan? plan=null;
        CancellationTokenSource? pending=null;
        int generation=0;bool dismissing=false;
        void Invalidate()
        {
            ++generation;pending?.Cancel();plan=null;dialog.IsPrimaryButtonEnabled=false;
            preview.ItemsSource=null;
            notice.Text=L("Preview required after any edit or selection change.","المعاينة مطلوبة بعد أي تعديل أو تغيير للتحديد.");
        }
        async Task DoPreview()
        {
            if(dismissing)return;
            Invalidate();int version=generation;using var cts=new CancellationTokenSource();
            pending=cts;
            notice.Text=L("Checking selected files…","جارٍ فحص الملفات المحددة…");
            try{
                int startValue=1;
                if(number.IsChecked==true&&!int.TryParse(start.Text,out startValue))
                    throw new IOException(L("Enter a valid start number.","أدخل رقم بداية صالحًا."));
                var chosen=list.SelectedItems.OfType<FileRow>().Select(row=>row.Entry).ToArray();
                var rule=new LocalFileManager.BatchRule(find.Text,replace.Text,prefix.Text,suffix.Text,number.IsChecked==true,startValue);
                var candidate=await LocalFileManager.PreviewBatchRenameAsync(listing.Path,chosen,rule,cts.Token);
                if(dismissing||closed||generation!=version)return;
                plan=candidate;
                preview.ItemsSource=plan.Items.Select(i=>Path.GetFileName(i.From)+"  →  "+Path.GetFileName(i.To)).ToArray();
                notice.Text=L($"Ready: {plan.Items.Count} files. No changes yet.",$"جاهز: {plan.Items.Count} ملفًا. لم تتغير الملفات بعد.");
                dialog.IsPrimaryButtonEnabled=true;
            }catch(OperationCanceledException){}
            catch(Exception error){
                if(!dismissing&&!closed&&generation==version)
                    notice.Text=L("Preview refused: ","تعذرت المعاينة: ")+error.Message;
            }finally{
                if(ReferenceEquals(pending,cts))pending=null;
            }
        }
        previewButton.Click+=async (_,_)=>await DoPreview();
        list.SelectionChanged+=(_,_)=>Invalidate();
        foreach(var box in new[]{find,replace,prefix,suffix,start})box.TextChanged+=(_,_)=>Invalidate();
        number.Checked+=(_,_)=>{start.IsEnabled=true;Invalidate();};
        number.Unchecked+=(_,_)=>{start.IsEnabled=false;Invalidate();};
        ContentDialogResult result;
        modal=true;
        try{result=await dialog.ShowAsync();}
        finally{
            dismissing=true;pending?.Cancel();modal=false;
        }
        if(result!=ContentDialogResult.Primary||plan==null||closed||vm.Page!="files")return;
        var exact=plan;
        await FileOperationAsync(async ct=>{
            await LocalFileManager.ApplyBatchRenameAsync(exact,ct);
            fileBatchUndo=exact;
            fileUndo=null;
            return L($"Batch renamed: {exact.Items.Count} files.",$"تمت إعادة التسمية الجماعية: {exact.Items.Count} ملفًا.");
        },false);
    }
}
