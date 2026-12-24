using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Windows.System;
using Windows.Data.Pdf;
using Windows.Storage.Streams;
using Ouzen.Files;

namespace Ouzen;

internal sealed partial class MainWindow
{
    sealed class FileTab(string path)
    {
        internal string Path=path, Query="", AppliedQuery="", Status="";
        internal readonly Stack<string> Back=new(), Forward=new();
        internal LocalFileManager.Listing? Listing;
        internal LocalFileManager.Entry? Selection;
        internal CancellationTokenSource? Load;
        internal int Generation;
        internal bool Loading;
        internal int Sort;
        internal bool Descending;
        internal LocalFileManager.AdvancedFilter Advanced=new(),AppliedAdvanced=new();
        internal string MinMiB="",MaxMiB="",AppliedMinMiB="",AppliedMaxMiB="";
        internal int ModifiedPeriod,AppliedModifiedPeriod;
        internal bool AdvancedOpen;
    }
    sealed class FilePane(string path)
    {
        internal readonly List<FileTab> Tabs=[new(path)];
        internal int Index;
        internal FileTab Current=>Tabs[Index];
        internal ListView? List;
        internal TextBlock? Status;
        internal TextBox? Address, FilterInput;
        internal TextBlock? Count;
        internal Action? SyncAdvancedControls;
    }
    public sealed record FileRow(string Icon,string Name,string Detail,LocalFileManager.Entry Entry);
    // A fixed-height native ListView keeps its default virtualizing ItemsStackPanel, even
    // though the existing Ouzen page uses an outer ScrollViewer for other controls.
    static readonly string FileRowXaml="""
      <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
        <Grid ColumnSpacing="10" Padding="5,4">
          <Grid.ColumnDefinitions><ColumnDefinition Width="Auto"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
          <FontIcon FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="19" Glyph="{Binding Icon}" VerticalAlignment="Center" />
          <StackPanel Grid.Column="1" Spacing="2">
            <TextBlock Text="{Binding Name}" TextTrimming="CharacterEllipsis" FontSize="14"/>
            <TextBlock Text="{Binding Detail}" TextTrimming="CharacterEllipsis" FontSize="11" Opacity="0.73"/>
          </StackPanel>
        </Grid>
      </DataTemplate>
      """;
    FilePane[]? filePanes;
    static string FileDefaultPath(Environment.SpecialFolder folder)
    {
        string path=Environment.GetFolderPath(folder);
        if(!string.IsNullOrWhiteSpace(path))return path;
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return string.IsNullOrWhiteSpace(home)?Path.GetPathRoot(Environment.SystemDirectory)??@"C:\":home;
    }
    FilePane[] FilePanes=>filePanes??=[new(FileDefaultPath(Environment.SpecialFolder.UserProfile)),
        new(FileDefaultPath(Environment.SpecialFolder.MyDocuments))];
    bool fileDual, fileBusy, filePinsLoaded;
    int activeFilePane;
    string fileStatus="";
    string[] filePins=[],fileDrives=[];
    LocalFileManager.MoveUndo? fileUndo;
    CancellationTokenSource? fileOperation, filePreview;
    TextBlock? fileOperationStatus;
    Button? fileCancel, fileUndoButton;
    string FilePinsPath=>Path.Combine(Library.Root,"FileManager","pins.json");

    void CancelFileLoads()
    {
        filePreview?.Cancel();
        if(filePanes==null)return;
        foreach(var pane in filePanes)
            foreach(var entry in pane.Tabs)entry.Load?.Cancel();
    }
    void CloseFileManager()
    {
        CancelFileLoads();fileOperation?.Cancel();
    }
    void UpdateFileOperation(string status)
    {
        fileStatus=status;
        if(fileOperationStatus!=null)fileOperationStatus.Text=status;
        if(fileCancel!=null)fileCancel.IsEnabled=fileOperation!=null;
        if(fileUndoButton!=null)fileUndoButton.IsEnabled=fileUndo!=null&&!fileBusy;
        if(fileBatchUndoButton!=null)fileBatchUndoButton.IsEnabled=fileBatchUndo!=null&&!fileBusy;
    }
    async Task FileOperationAsync(Func<CancellationToken,Task<string>> action,bool cancellable=true)
    {
        if(fileBusy||closed)return;
        fileBusy=true;
        using var cts=new CancellationTokenSource();
        var token=cancellable?cts.Token:CancellationToken.None;
        fileOperation=cancellable?cts:null;
        UpdateFileOperation(L("Working…","جارٍ تنفيذ العملية…"));
        try{var line=await action(token);UpdateFileOperation(line);}
        catch(OperationCanceledException){UpdateFileOperation(L("Cancelled. Completed operations are not undone.","أُلغيت العملية. لا تُعكس العمليات المكتملة بالفعل."));}
        catch(Exception error){UpdateFileOperation(L("Action not completed: ","لم تكتمل العملية: ")+error.Message);}
        finally{
            fileBusy=false;fileOperation=null;
            UpdateFileOperation(fileStatus);
            if(vm.Page=="files"&&!closed)await ReloadFilePanes();
        }
    }
    async Task LoadFilePins()
    {
        if(filePinsLoaded)return;
        filePinsLoaded=true;
        try{
            var local=await Task.Run(()=>(Pins:LocalFileManager.LoadPins(FilePinsPath),Drives:LocalFileManager.LocalDriveRoots()));
            filePins=local.Pins;fileDrives=local.Drives;
            if(vm.Page=="files"&&!closed)Draw();
        }catch(Exception error){UpdateFileOperation(L("Locations unavailable: ","تعذر إظهار الأماكن: ")+error.Message);}
    }
    async Task ChangeFilePins(string path,bool add)
    {
        await FileOperationAsync(async ct=>{
            string key=await Task.Run(()=>LocalFileManager.RequirePath(path,true),ct);
            var list=filePins.Where(v=>!string.Equals(v,key,StringComparison.OrdinalIgnoreCase)).ToList();
            if(add)list.Insert(0,key);
            if(list.Count>32)throw new IOException(L("Up to 32 pinned folders.","يمكن تثبيت 32 مجلدًا كحد أقصى."));
            var values=list.ToArray();ct.ThrowIfCancellationRequested();
            await Task.Run(()=>LocalFileManager.SavePins(FilePinsPath,values),ct);
            filePins=values;
            if(vm.Page=="files"&&!closed)Draw();
            return add?L("Folder pinned.","تم تثبيت المجلد."):L("Pin removed.","أزيل المجلد من المثبتات.");
        });
    }
    FilePane CurrentFilePane=>FilePanes[activeFilePane];
    string FileBaseName(string path)
    {
        var value=Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        return string.IsNullOrWhiteSpace(value)?path:value;
    }
    void SyncFileQuery(int index,bool updateInput=true)
    {
        var pane=FilePanes[index];string query=pane.Current.Query;
        if(updateInput&&pane.FilterInput!=null&&pane.FilterInput.Text!=query)pane.FilterInput.Text=query;
        if(activeFilePane!=index)return;
        vm.Query=query;
        // TextChanged can arrive after a programmatic Text assignment, even after
        // Stop(). FileFilterChanged also rejects the exact authoritative query echo.
        delay.Stop();
        if(search.Text!=query)search.Text=query;
        delay.Stop();
    }
    void ActivateFilePane(int index)
    {
        activeFilePane=index;SyncFileQuery(index,false);
        foreach(var (pane,i) in FilePanes.Select((p,i)=>(p,i)))
            if(pane.Count!=null)pane.Count.Opacity=activeFilePane==i?1:.65;
    }
    void ApplyFileFilter(int index,string value)
    {
        var pane=FilePanes[index];var current=pane.Current;
        // Commit the user's intended query (including empty) BEFORE activating the
        // pane or syncing the toolbar. A deferred echo cannot resurrect an old query.
        current.Query=value.Trim();
        ActivateFilePane(index);SyncFileQuery(index);
        _=ReadFilePane(index,current.Path,current.Query,FileNav.Refresh);
    }
    enum FileNav { New, Back, Forward, Refresh }
    async Task ReadFilePane(int index,string path,string filter="",FileNav kind=FileNav.New)
    {
        var pane=FilePanes[index];var current=pane.Current;
        filter=filter.Trim();
        if(current.Query!=filter){current.Query=filter;SyncFileQuery(index);}
        current.Load?.Cancel();
        using var cts=new CancellationTokenSource();
        current.Load=cts;int generation=++current.Generation;
        current.Loading=true;
        current.Status=L("Reading folder…","جارٍ قراءة المجلد…");
        RenderFilePane(index);
        string old=current.Path;
        // Keep the exact immutable advanced request alongside the authoritative
        // name query. Only the newest successful generation becomes applied.
        var advanced=current.Advanced;
        string min=current.MinMiB,max=current.MaxMiB;
        int period=current.ModifiedPeriod;
        void RestoreAdvanced()
        {
            current.Advanced=current.AppliedAdvanced;
            current.MinMiB=current.AppliedMinMiB;current.MaxMiB=current.AppliedMaxMiB;
            current.ModifiedPeriod=current.AppliedModifiedPeriod;
            if(ReferenceEquals(pane.Current,current))pane.SyncAdvancedControls?.Invoke();
        }
        try{
            var result=await LocalFileManager.ListAsync(path,filter,cts.Token,advanced);
            if(closed||current.Generation!=generation||!ReferenceEquals(pane.Current,current))return;
            if(kind==FileNav.New&&!string.Equals(old,result.Path,StringComparison.OrdinalIgnoreCase)){
                if(current.Back.Count>=32)current.Back.Clear();
                current.Back.Push(old);current.Forward.Clear();
            }else if(kind==FileNav.Back&&current.Back.Count>0){
                current.Back.Pop();current.Forward.Push(old);
            }else if(kind==FileNav.Forward&&current.Forward.Count>0){
                current.Forward.Pop();current.Back.Push(old);
            }
            current.Path=result.Path;current.AppliedQuery=filter;current.Listing=result;
            current.AppliedAdvanced=advanced;current.AppliedMinMiB=min;current.AppliedMaxMiB=max;
            current.AppliedModifiedPeriod=period;
            current.Selection=result.Entries.FirstOrDefault(x=>x.Path==current.Selection?.Path);
            current.Status=(result.Limited?L("Limited view; filter within the first 30,000 names, or use Windows Explorer for larger folders.","النتائج محدودة؛ التصفية لأول 30,000 اسم فقط، استخدم مستكشف ويندوز للمجلدات الأكبر."):
                L("Folder loaded.","تم تحميل المجلد.")) +(result.Skipped>0?L($" {result.Skipped} inaccessible items skipped.",$" تم تجاوز {result.Skipped} عنصرًا لا يمكن الوصول إليه."):"");
        }catch(OperationCanceledException){
            if(current.Generation==generation){
                current.Query=current.AppliedQuery;RestoreAdvanced();current.Status=L("Reading cancelled.","أُلغيت القراءة.");
                if(ReferenceEquals(pane.Current,current))SyncFileQuery(index);
            }
        }catch(Exception error){
            if(current.Generation==generation){
                current.Query=current.AppliedQuery;RestoreAdvanced();current.Status=L("Folder unavailable: ","المجلد غير متاح: ")+error.Message;
                if(ReferenceEquals(pane.Current,current))SyncFileQuery(index);
            }
        }finally{
            if(current.Generation==generation){current.Load=null;current.Loading=false;}
            if(!closed&&vm.Page=="files"&&ReferenceEquals(pane.Current,current)&&current.Generation==generation){
                // Navigation redraws breadcrumb/tab labels, but filter refresh just updates the list.
                if(kind!=FileNav.Refresh && current.Listing!=null&&!string.Equals(old,current.Path,StringComparison.OrdinalIgnoreCase))Draw();
                else RenderFilePane(index);
            }
        }
    }
    async Task ReloadFilePanes()
    {
        var first=FilePanes[0].Current;
        var tasks=new List<Task>{ReadFilePane(0,first.Path,first.Query,FileNav.Refresh)};
        if(fileDual){var second=FilePanes[1].Current;tasks.Add(ReadFilePane(1,second.Path,second.Query,FileNav.Refresh));}
        await Task.WhenAll(tasks);
    }
    void FileFilterChanged(string filter)
    {
        filter=filter.Trim();
        // The toolbar and local input represent the same per-tab query. Ignore
        // delayed TextChanged events caused by synchronization, not real edits.
        if(filter==CurrentFilePane.Current.Query)return;
        ApplyFileFilter(activeFilePane,filter);
    }
    void NewFileTab(int index)
    {
        var pane=FilePanes[index];
        if(pane.Tabs.Count>=8){UpdateFileOperation(L("Up to 8 tabs in each pane.","يمكن فتح 8 تبويبات في كل جزء."));return;}
        pane.Current.Load?.Cancel();
        pane.Tabs.Add(new(pane.Current.Path));pane.Index=pane.Tabs.Count-1;
        ActivateFilePane(index);Draw();
    }
    void SwitchFileTab(int index,int tabIndex)
    {
        var pane=FilePanes[index];
        pane.Current.Load?.Cancel();pane.Index=tabIndex;
        ActivateFilePane(index);Draw();
    }
    void CloseFileTab(int index)
    {
        var pane=FilePanes[index];if(pane.Tabs.Count<=1)return;
        pane.Current.Load?.Cancel();pane.Tabs.RemoveAt(pane.Index);pane.Index=Math.Min(pane.Index,pane.Tabs.Count-1);
        ActivateFilePane(index);Draw();
    }
    async Task OpenFileSelection(int index,LocalFileManager.Entry? target=null)
    {
        var selected=target??FilePanes[index].Current.Selection;
        if(selected==null||FilePanes[index].Current.Loading)return;
        if(selected.Link){UpdateFileOperation(L("Links and cloud placeholders are not followed.","لا تُفتح نقاط الربط أو الملفات السحابية الوهمية تلقائيًا."));return;}
        if(selected.Directory){await ReadFilePane(index,selected.Path);return;}
        if(LocalFileManager.IsPotentialProgram(selected.Path)&&!await Confirm(L("Open this executable or shortcut with Windows?\n","هل تريد تشغيل هذا الملف التنفيذي أو الاختصار في ويندوز؟\n")+selected.Path))return;
        try{
            string path=await Task.Run(()=>LocalFileManager.RequirePath(selected.Path,false));
            await Task.Run(()=>{using var opened=Process.Start(new ProcessStartInfo(path){UseShellExecute=true});});
        }catch(Exception error){UpdateFileOperation(error.Message);}
    }
    async Task PreviewFileSelection(int index)
    {
        var selected=FilePanes[index].Current.Selection;
        if(selected==null||selected.Directory||selected.Link||FilePanes[index].Current.Loading)return;
        filePreview?.Cancel();
        using var cts=new CancellationTokenSource();
        filePreview=cts;
        try{
            var form=Stack(12);form.Children.Add(Txt(selected.Name,18,true));
            form.Children.Add(Hint(selected.Path));
            if(LocalFileManager.TextSupported(selected.Path)){
                string text=await LocalFileManager.TextPreviewAsync(selected.Path,cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                form.Children.Add(new TextBox{Text=text,IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
                    Height=340,FontFamily=new FontFamily("Consolas"),HorizontalAlignment=HorizontalAlignment.Stretch});
            }else if(LocalFileManager.ImageSupported(selected.Path)||LocalFileManager.PdfSupported(selected.Path)){
                bool pdf=LocalFileManager.PdfSupported(selected.Path);
                string path=await LocalFileManager.ValidatePreviewAsync(selected.Path,pdf?24*1024*1024:LocalFileManager.ImagePreviewLimit,cts.Token);
                var file=await StorageFile.GetFileFromPathAsync(path);
                var bitmap=new BitmapImage{DecodePixelWidth=800};
                if(pdf){
                    var document=await PdfDocument.LoadFromFileAsync(file);
                    cts.Token.ThrowIfCancellationRequested();
                    if(document.PageCount==0)throw new IOException(L("PDF has no pages.","ملف PDF لا يحتوي صفحات."));
                    using var page=document.GetPage(0);
                    using var stream=new InMemoryRandomAccessStream();
                    await page.RenderToStreamAsync(stream,new PdfPageRenderOptions{DestinationWidth=800});
                    stream.Seek(0);await bitmap.SetSourceAsync(stream);
                    form.Children.Add(Hint(L($"First page of {document.PageCount}",$"الصفحة الأولى من {document.PageCount}")));
                }else{
                    using var stream=await file.OpenAsync(FileAccessMode.Read);
                    await bitmap.SetSourceAsync(stream);
                }
                cts.Token.ThrowIfCancellationRequested();
                form.Children.Add(new Image{Source=bitmap,Stretch=Stretch.Uniform,MaxHeight=400});
            }else{
                form.Children.Add(Hint(L("No built-in preview for this format. Open it in its Windows app if desired.","لا توجد معاينة مدمجة لهذا التنسيق. يمكنك فتحه بتطبيق ويندوز المختص.")));
            }
            cts.Token.ThrowIfCancellationRequested();
            if(!closed&&vm.Page=="files")
                await Dialog(L("File preview","معاينة الملف"),form,L("Close","إغلاق"));
        }catch(OperationCanceledException){}
        catch(Exception error){UpdateFileOperation(L("Preview unavailable: ","المعاينة غير متاحة: ")+error.Message);}
        finally{if(ReferenceEquals(filePreview,cts))filePreview=null;}
    }
    async Task TransferFileSelection(int index,bool move)
    {
        var selected=FilePanes[index].Current.Selection;if(selected==null||selected.Link||fileBusy||FilePanes[index].Current.Loading)return;
        string? parent=fileDual?FilePanes[1-index].Current.Path:(await Folder())?.Path;
        if(parent==null)return;
        if(!await Confirm((move?L("Move this item without overwriting?","نقل العنصر دون استبدال أي ملف؟"):
            L("Copy this item without overwriting?","نسخ العنصر دون استبدال أي ملف؟"))+"\n"+selected.Path+"\n→ "+parent))return;
        await FileOperationAsync(async ct=>{
            var result=move?await LocalFileManager.MoveAsync(selected,parent,selected.Name,ct):await LocalFileManager.CopyAsync(selected,parent,ct);
            if(move)fileUndo=result.Undo;
            return (move?L("Moved to: ","تم النقل إلى: "):L("Copied to: ","تم النسخ إلى: "))+result.Destination;
        });
    }
    async Task RenameFileSelection(int index)
    {
        var selected=FilePanes[index].Current.Selection;if(selected==null||selected.Link||fileBusy||FilePanes[index].Current.Loading)return;
        var name=await Prompt(L("New name (include extension)","الاسم الجديد (مع الامتداد)"),selected.Name);
        if(string.IsNullOrWhiteSpace(name)||name==selected.Name)return;
        if(!await Confirm(L("Rename this item without overwriting?\n","إعادة تسمية هذا العنصر دون استبدال؟\n")+selected.Path+"\n→ "+name))return;
        await FileOperationAsync(async ct=>{
            var r=await LocalFileManager.MoveAsync(selected,Path.GetDirectoryName(selected.Path)!,name,ct);
            fileUndo=r.Undo;return L("Renamed: ","تمت إعادة التسمية: ")+r.Destination;
        });
    }
    async Task RecycleFileSelection(int index)
    {
        var selected=FilePanes[index].Current.Selection;
        if(selected==null||selected.Directory||selected.Link||fileBusy||FilePanes[index].Current.Loading)return;
        if(!await Confirm(L("Send this file to the Windows Recycle Bin? If Windows cannot recycle it, cancel its shell warning. Ouzen does not offer permanent deletion.\n",
            "إرسال هذا الملف إلى سلة محذوفات ويندوز؟ إذا تعذّر تدويره، ألغِ تحذير ويندوز. لا يوفّر أوزن الحذف النهائي.\n")+selected.Path))return;
        await FileOperationAsync(async ct=>{
            string exact=await Task.Run(()=>LocalFileManager.RequireSelection(selected));
            await RecycleFile.SendAsync(exact,hwnd);
            return L("Recycle operation completed through Windows. Restore from the Recycle Bin if needed.","اكتملت العملية بواسطة سلة ويندوز. يمكنك الاستعادة من السلة عند الحاجة.");
        },false);
    }
    async Task FileUndoAsync()
    {
        if(fileUndo is not {} entry||fileBusy)return;
        if(!await Confirm(L("Return the unchanged file to its original name and location?\n","إعادة الملف الذي لم يتغيّر إلى اسمه وموقعه الأصلي؟\n")+entry.To+"\n→ "+entry.From))return;
        await FileOperationAsync(async ct=>{await LocalFileManager.UndoAsync(entry,ct);fileUndo=null;return L("Move undone.","تم التراجع عن النقل.");});
    }

    string FileEntryDetails(LocalFileManager.Entry entry)
    {
        if(entry.Link)return L("Linked / cloud placeholder","رابط / ملف سحابي وهمي");
        string size=entry.Directory?L("Folder","مجلد"):entry.Bytes is long bytes?bytes.ToString("N0")+L(" B"," بايت"):L("Unknown","غير معروف");
        return size+"   ·   "+entry.LastWriteUtc.ToLocalTime().ToString("g");
    }
    void RenderFilePane(int index)
    {
        if(vm.Page!="files"||closed)return;
        var pane=FilePanes[index];var current=pane.Current;
        if(pane.List==null||pane.Status==null||pane.Count==null)return;
        pane.Status.Text=current.Status;
        pane.Count.Text=current.Listing is {} listing
            ?L($"{listing.Entries.Length:N0} shown", $"عدد العناصر المعروضة {listing.Entries.Length:N0}")+(listing.Limited?" +":"")
            :L("No listing","لا توجد قائمة");
        pane.List.IsEnabled=!current.Loading;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(pane.List,
            !current.Loading&&current.Listing!=null?current.Listing.Path:"");
        if(current.Loading||current.Listing==null)return;
        IOrderedEnumerable<LocalFileManager.Entry> folders=current.Listing.Entries.OrderBy(e=>!e.Directory);
        var sorted=current.Sort switch{
            1=>current.Descending?folders.ThenByDescending(e=>e.LastWriteUtc):folders.ThenBy(e=>e.LastWriteUtc),
            2=>current.Descending?folders.ThenByDescending(e=>e.Bytes??0):folders.ThenBy(e=>e.Bytes??0),
            _=>current.Descending?folders.ThenByDescending(e=>e.Name,StringComparer.CurrentCultureIgnoreCase):folders.ThenBy(e=>e.Name,StringComparer.CurrentCultureIgnoreCase)
        };
        var rows=sorted.Select(e=>new FileRow(e.Link?"\uE71B":e.Directory?"\uE8B7":"\uE8A5",e.Name,FileEntryDetails(e),e)).ToArray();
        var selected=rows.FirstOrDefault(r=>r.Entry.Path==current.Selection?.Path);
        pane.List.ItemsSource=rows;
        pane.List.SelectedItem=selected;
        current.Selection=selected?.Entry;
    }
    Button FileButton(string title,Action action,bool primary=false,string? glyph=null)
    {
        var button=Act(title,action,primary,glyph);button.MinHeight=38;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button,title);
        return button;
    }
    Button FilePaneAction(int index,string key,string title,Action action)
    {
        var button=FileButton(title,action);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button,"Ouzen.Files."+key+(index+1));
        return button;
    }
    void FilePage()
    {
        if(!filePinsLoaded)_=LoadFilePins();
        var state=FilePanes;
        ActivateFilePane(activeFilePane);
        var top=Section(L("Ouzen File Manager","مدير ملفات أوزن"),
            L("A local file workspace. Files stay where they are until you choose a file action. Explorer remains unchanged.",
                "مساحة عمل للملفات المحلية. تبقى الملفات في أماكنها حتى تختار إجراءً. لا يتغيّر مستكشف ويندوز."));
        top.Children.Add(Strip(
            FileButton(fileDual?L("Single pane","جزء واحد"):L("Dual pane","جزءان"),()=>{
                fileDual=!fileDual;
                if(!fileDual){state[1].Current.Load?.Cancel();activeFilePane=0;}
                ActivateFilePane(activeFilePane);Draw();
            },true,"\uE89F"),
            FileButton(L("Choose folder","اختر مجلدًا"),()=>_=ChooseFileFolder(activeFilePane),false,"\uE8B7"),
            FileButton(L("Refresh folders","تحديث المجلدات"),()=>_=ReloadFilePanes(),false,"\uE72C"),
            fileUndoButton=FileButton(L("Undo last file move","تراجع عن آخر نقل ملف"),()=>_=FileUndoAsync(),false,"\uE7A7"),
            fileCancel=FileButton(L("Cancel operation","إلغاء العملية"),()=>fileOperation?.Cancel())));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(fileUndoButton,"Ouzen.Files.Undo");
        fileUndoButton.IsEnabled=fileUndo!=null&&!fileBusy;fileCancel.IsEnabled=fileOperation!=null;
        fileBatchUndoButton=FileButton(L("Undo batch rename","تراجع عن إعادة التسمية الجماعية"),()=>_=UndoFileBatchAsync(),false,"\uE7A7");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(fileBatchUndoButton,"Ouzen.Files.BatchUndo");
        fileBatchUndoButton.IsEnabled=fileBatchUndo!=null&&!fileBusy;top.Children.Add(Strip(fileBatchUndoButton));
        fileOperationStatus=Hint(fileStatus);Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(fileOperationStatus,"Ouzen.Files.Status");top.Children.Add(fileOperationStatus);
        var pins=Section(L("Pinned locations","الأماكن المثبتة"));
        var quickPaths=new[]{(L("Home folder","مجلد المستخدم"),Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
            (L("Desktop","سطح المكتب"),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)),
            (L("Documents","المستندات"),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
            (L("Downloads","التنزيلات"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")),
            (L("Pictures","الصور"),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures))};
        var chips=new List<UIElement>();
        foreach(var (caption,path) in quickPaths)
            if(!string.IsNullOrWhiteSpace(path))chips.Add(FileButton(caption,()=>_=ReadFilePane(activeFilePane,path)));
        foreach(string drive in fileDrives)
            chips.Add(FileButton(drive,()=>_=ReadFilePane(activeFilePane,drive)));
        foreach(string path in filePins)
            chips.Add(FileButton(FileBaseName(path),()=>_=ReadFilePane(activeFilePane,path)));
        pins.Children.Add(Strip(chips.ToArray()));
        pins.Children.Add(Strip(FileButton(L("Pin current folder","تثبيت المجلد الحالي"),()=>_=ChangeFilePins(CurrentFilePane.Current.Path,true)),
            FileButton(L("Unpin current folder","إلغاء تثبيت المجلد الحالي"),()=>_=ChangeFilePins(CurrentFilePane.Current.Path,false))));
        var panes=new Grid{ColumnSpacing=12,RowSpacing=12,FlowDirection=Reading};
        bool sideBySide=fileDual&&CanvasWidth>740;
        panes.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
        if(sideBySide)panes.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
        if(fileDual&&!sideBySide){panes.RowDefinitions.Add(new(){Height=GridLength.Auto});panes.RowDefinitions.Add(new(){Height=GridLength.Auto});}
        for(int i=0;i<(fileDual?2:1);i++){
            var card=BuildFilePane(i);
            if(i==1){if(sideBySide)Grid.SetColumn(card,1);else Grid.SetRow(card,1);}
            panes.Children.Add(card);
        }
        items.Children.Add(panes);
        items.Children.Add(Hint(L("Local drives only; links and cloud placeholders are not followed. Large folders are bounded to 4,000 matches / 30,000 scanned names; larger folders can be opened in Windows Explorer. Folder copy is capped at 30,000 entries. Undo is only available for unchanged file moves up to 64 MiB. No overwrite or permanent-delete command.",
            "الأقراص المحلية فقط؛ لا تُتبع الروابط والملفات السحابية الوهمية. تعرض المجلدات الكبيرة حتى 4,000 نتيجة / 30,000 اسم مفحوص؛ استخدم مستكشف ويندوز للمجلدات الأكبر. نسخ المجلد محدود بـ30,000 عنصر. التراجع متاح فقط لنقل الملفات غير المعدّلة حتى 64 ميبيبايت. لا يوجد استبدال أو أمر حذف نهائي.")));
        for(int i=0;i<(fileDual?2:1);i++)if(!state[i].Current.Loading&&state[i].Current.Listing==null)
            _=ReadFilePane(i,state[i].Current.Path,state[i].Current.Query,FileNav.Refresh);
    }
    async Task OpenFolderInWindows(int index)
    {
        try{
            string chosen=FilePanes[index].Current.Path;
            string path=await Task.Run(()=>LocalFileManager.RequirePath(chosen,true));
            var start=new ProcessStartInfo("explorer.exe"){UseShellExecute=true};
            start.ArgumentList.Add(path);
            await Task.Run(()=>{using var opened=Process.Start(start);});
        }catch(Exception error){UpdateFileOperation(error.Message);}
    }
    async Task ChooseFileFolder(int index)
    {
        if(await Folder() is {} folder)await ReadFilePane(index,folder.Path);
    }
    Border BuildFilePane(int index)
    {
        var pane=FilePanes[index];var current=pane.Current;
        var content=Stack(9);content.FlowDirection=Reading;
        var title=Row(8);
        var select=FileButton(index==0?L("Pane 1","الجزء الأول"):L("Pane 2","الجزء الثاني"),()=>ActivateFilePane(index),activeFilePane==index);
        title.Children.Add(select);pane.Count=Hint("");title.Children.Add(pane.Count);
        content.Children.Add(title);
        var tabs=new List<UIElement>();
        for(int t=0;t<pane.Tabs.Count;t++){
            int k=t;var tab=FileButton(FileBaseName(pane.Tabs[t].Path),()=>SwitchFileTab(index,k),t==pane.Index);
            tab.MaxWidth=190;Tip(tab,pane.Tabs[t].Path);tabs.Add(tab);
        }
        var newTab=FileButton("+",()=>NewFileTab(index),false,"\uE710");Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(newTab,L("New tab","تبويب جديد"));Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(newTab,"Ouzen.Files.NewTab"+(index+1));tabs.Add(newTab);
        if(pane.Tabs.Count>1)tabs.Add(FileButton(L("Close tab","إغلاق التبويب"),()=>CloseFileTab(index)));
        content.Children.Add(Strip(tabs.ToArray()));
        var back=FileButton(L("Back","رجوع"),()=>{if(current.Back.Count>0)_=ReadFilePane(index,current.Back.Peek(),"",FileNav.Back);});back.IsEnabled=current.Back.Count>0;
        var next=FileButton(L("Forward","تقدّم"),()=>{if(current.Forward.Count>0)_=ReadFilePane(index,current.Forward.Peek(),"",FileNav.Forward);});next.IsEnabled=current.Forward.Count>0;
        var up=FileButton(L("Up","أعلى"),()=>{if(Path.GetDirectoryName(current.Path) is string parent)_=ReadFilePane(index,parent);});
        content.Children.Add(Strip(back,next,up,FileButton(L("Cancel reading","إلغاء القراءة"),()=>current.Load?.Cancel())));
        // Actual breadcrumb buttons navigate to any ancestor; address box entry is explicit.
        var crumbs=new List<UIElement>();string? cursor=current.Path;
        var ancestry=new Stack<string>();
        while(!string.IsNullOrWhiteSpace(cursor)&&ancestry.Count<24){ancestry.Push(cursor);cursor=Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(cursor));}
        foreach(string ancestor in ancestry)crumbs.Add(FileButton(FileBaseName(ancestor),()=>_=ReadFilePane(index,ancestor)));
        content.Children.Add(Strip(crumbs.ToArray()));
        var address=new TextBox{Text=current.Path,PlaceholderText=L("Local folder path","مسار مجلد محلي"),FlowDirection=FlowDirection.LeftToRight};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(address,"Ouzen.Files.Address"+(index+1));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(address,L("Local folder path","مسار مجلد محلي"));
        pane.Address=address;
        address.KeyDown+=(_,e)=>{if(e.Key==VirtualKey.Enter){e.Handled=true;ActivateFilePane(index);_=ReadFilePane(index,address.Text);}};
        var addressGrid=new Grid{ColumnSpacing=6};addressGrid.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});addressGrid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        addressGrid.Children.Add(address);
        var go=FileButton(L("Go","انتقال"),()=>{ActivateFilePane(index);_=ReadFilePane(index,address.Text);});Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(go,"Ouzen.Files.Go"+(index+1));Grid.SetColumn(go,1);addressGrid.Children.Add(go);
        content.Children.Add(addressGrid);
        content.Children.Add(Strip(FileButton(L("Open folder in Explorer","فتح المجلد في مستكشف ويندوز"),()=>_=OpenFolderInWindows(index))));
        var filter=new TextBox{Text=current.Query,PlaceholderText=L("Filter names in this folder","تصفية الأسماء في هذا المجلد")};
        pane.FilterInput=filter;
        filter.KeyDown+=(_,e)=>{if(e.Key==VirtualKey.Enter){e.Handled=true;ApplyFileFilter(index,filter.Text);}};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(filter,"Ouzen.Files.FilterText"+(index+1));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(filter,L("Filter names","تصفية الأسماء"));
        var filterGrid=new Grid{ColumnSpacing=6};filterGrid.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});filterGrid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        filterGrid.Children.Add(filter);
        var apply=FileButton(L("Filter","تصفية"),()=>ApplyFileFilter(index,filter.Text));Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(apply,"Ouzen.Files.Filter"+(index+1));Grid.SetColumn(apply,1);filterGrid.Children.Add(apply);
        content.Children.Add(filterGrid);
        content.Children.Add(BuildAdvancedFileFilter(index,current,filter));
        var sort=new ComboBox{ItemsSource=Ar?new[]{"الاسم","تاريخ التعديل","الحجم"}:new[]{"Name","Modified","Size"},SelectedIndex=current.Sort,MinWidth=136};
        sort.SelectionChanged+=(_,_)=>{if(sort.SelectedIndex>=0){current.Sort=sort.SelectedIndex;RenderFilePane(index);}};
        var order=FileButton(current.Descending?L("Descending","تنازلي"):L("Ascending","تصاعدي"),()=>{
            current.Descending=!current.Descending;Draw();
        });
        content.Children.Add(Strip(sort,order));
        var list=new ListView{Height=Math.Clamp(root.ActualHeight-330,225,540),SelectionMode=ListViewSelectionMode.Single,
            ItemTemplate=(DataTemplate)XamlReader.Load(FileRowXaml),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(list,"Ouzen.Files.Pane"+(index+1));
        pane.List=list;
        list.ContainerContentChanging+=(_,args)=>{
            if(args.ItemContainer is {} item&&args.Item is FileRow file)
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(item,file.Name);
        };
        list.SelectionChanged+=(_,_)=>{current.Selection=(list.SelectedItem as FileRow)?.Entry;};
        list.PointerPressed+=(_,_)=>ActivateFilePane(index);
        list.DoubleTapped+=(_,e)=>{
            // A double-click in empty list space must never open a stale selection.
            DependencyObject? node=e.OriginalSource as DependencyObject;
            while(node!=null&&node!=list&&node is not ListViewItem)node=VisualTreeHelper.GetParent(node);
            if(node is ListViewItem row&&row.Content is FileRow item){
                e.Handled=true;_=OpenFileSelection(index,item.Entry);
            }
        };
        list.KeyDown+=(_,e)=>{
            if(e.Key==VirtualKey.Enter){e.Handled=true;_=OpenFileSelection(index);}
            else if(e.Key==VirtualKey.Space){e.Handled=true;_=PreviewFileSelection(index);}
        };
        content.Children.Add(list);
        content.Children.Add(Strip(
            FileButton(L("Open","فتح"),()=>_=OpenFileSelection(index),true),
            FilePaneAction(index,"Preview",L("Preview","معاينة"),()=>_=PreviewFileSelection(index)),
            FilePaneAction(index,"Copy",L("Copy","نسخ"),()=>_=TransferFileSelection(index,false)),
            FilePaneAction(index,"Move",L("Move","نقل"),()=>_=TransferFileSelection(index,true)),
            FilePaneAction(index,"Rename",L("Rename","إعادة تسمية"),()=>_=RenameFileSelection(index)),
            FilePaneAction(index,"BatchRename",L("Batch rename","إعادة تسمية جماعية"),()=>_=OpenFileBatchRename(index)),
            FilePaneAction(index,"Recycle",L("Recycle file","إرسال الملف للسلة"),()=>_=RecycleFileSelection(index)),
            FileButton(L("New folder","مجلد جديد"),()=>_=CreateFileFolder(index))));
        pane.Status=Hint("");Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(pane.Status,"Ouzen.Files.ListStatus"+(index+1));content.Children.Add(pane.Status);
        RenderFilePane(index);
        return new Border{Background=Brush(surface),CornerRadius=new CornerRadius(18),BorderBrush=Brush(border),BorderThickness=new Thickness(1),Padding=new Thickness(12),Child=content};
    }
    async Task CreateFileFolder(int index)
    {
        if(fileBusy)return;
        string parent=FilePanes[index].Current.Path;
        var name=await Prompt(L("New folder name","اسم المجلد الجديد"));
        if(string.IsNullOrWhiteSpace(name))return;
        await FileOperationAsync(async ct=>{string dest=await LocalFileManager.NewFolderAsync(parent,name,ct);return L("Folder created: ","تم إنشاء المجلد: ")+dest;});
    }
}
