using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Markup;
using Windows.System;
using Windows.Data.Pdf;
using Windows.Storage.Streams;
using Windows.Media.Core;
using Windows.Media.Playback;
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
        internal bool Loading, Restored;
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
        internal TextBlock? Count, SelectionHint, EmptyHint;
        internal Border? Card;
        internal Button? SelectButton;
        internal ProgressRing? LoadingIndicator;
        internal Action? SyncAdvancedControls;
        internal StackPanel? PreviewContent;
        // One bounded row snapshot per visible pane; redraws must not recreate
        // thousands of rows, metadata strings, brushes or selection peers.
        internal LocalFileManager.Listing? RowsListing;
        internal LocalFileManager.FileLabel[]? RowsLabels;
        internal FileRow[] Rows=[];
        internal int RowsSort=-1;
        internal bool RowsDescending, RowsArabic, UpdatingRows;
        internal Button? CancelRead;
    }
    public sealed record FileRow(string Icon,string Name,string Detail,LocalFileManager.Entry Entry,Brush? TagBrush=null);
    // A fixed-height native ListView keeps its default virtualizing ItemsStackPanel, even
    // though the existing Ouzen page uses an outer ScrollViewer for other controls.
    static readonly string FileRowXaml="""
      <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
        <Grid ColumnSpacing="9" Padding="6,3">
          <Grid.ColumnDefinitions><ColumnDefinition Width="Auto"/><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
          <Border Width="31" Height="31" CornerRadius="8" Background="#117F7F7F">
            <FontIcon FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="17" Glyph="{Binding Icon}" VerticalAlignment="Center" HorizontalAlignment="Center" />
          </Border>
          <StackPanel Grid.Column="1" Spacing="1" VerticalAlignment="Center">
            <TextBlock Text="{Binding Name}" TextTrimming="CharacterEllipsis" FontSize="14" FontWeight="SemiBold"/>
            <TextBlock Text="{Binding Detail}" TextTrimming="CharacterEllipsis" FontSize="11" Opacity="0.73"/>
          </StackPanel>
          <Ellipse Grid.Column="2" Width="10" Height="10" Fill="{Binding TagBrush}" VerticalAlignment="Center" />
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
    FilePane[] FilePanes=>filePanes??=RestoreFilePanes();
    bool fileDual, fileBusy, filePinsLoaded, fileLocationsExpanded;
    int activeFilePane;
    string fileStatus="";
    string[] filePins=[],fileDrives=[];
    LocalFileManager.MoveUndo? fileUndo;
    CancellationTokenSource? fileOperation, filePreview;
    TextBlock? fileOperationStatus;
    Button? fileCancel, fileUndoButton;
    FrameworkElement? fileOperationActions;
    string FilePinsPath=>Path.Combine(Library.Root,"FileManager","pins.json");

    void CancelFileLoads()
    {
        ReleaseInlinePreview();
        if(filePanes==null)return;
        foreach(var pane in filePanes){
            foreach(var entry in pane.Tabs)entry.Load?.Cancel();
            // Hidden pages should not keep a virtualized visual list or its row
            // presentation snapshot alive. The tab's bounded listing is retained.
            pane.UpdatingRows=true;
            try{if(pane.List!=null)pane.List.ItemsSource=null;}
            finally{pane.UpdatingRows=false;}
            pane.List=null;pane.Rows=[];pane.RowsListing=null;pane.RowsLabels=null;
        }
    }
    void CloseFileManager()
    {
        PersistFileSession();CancelFileLoads();fileOperation?.Cancel();fileThumbs.Clear();fileThumbOrder.Clear();
    }
    void UpdateFileOperation(string status)
    {
        fileStatus=status;
        if(fileOperationStatus!=null){
            fileOperationStatus.Text=status;
            fileOperationStatus.Visibility=string.IsNullOrEmpty(status)?Visibility.Collapsed:Visibility.Visible;
        }
        RefreshFileCommandAvailability();
    }
    void RefreshFileCommandAvailability()
    {
        // Navigation is always visible. Operation controls appear only when
        // the actual action is relevant, never as a permanent row of disabled tiles.
        bool canCancel=fileOperation!=null, hasUndo=fileUndo!=null, hasBatchUndo=fileBatchUndo!=null;
        if(fileCancel!=null){fileCancel.IsEnabled=canCancel;fileCancel.Visibility=canCancel?Visibility.Visible:Visibility.Collapsed;}
        if(fileUndoButton!=null){fileUndoButton.IsEnabled=hasUndo&&!fileBusy;fileUndoButton.Visibility=hasUndo?Visibility.Visible:Visibility.Collapsed;}
        if(fileBatchUndoButton!=null){fileBatchUndoButton.IsEnabled=hasBatchUndo&&!fileBusy;fileBatchUndoButton.Visibility=hasBatchUndo?Visibility.Visible:Visibility.Collapsed;}
        if(fileOperationActions!=null)fileOperationActions.Visibility=canCancel||hasUndo||hasBatchUndo?Visibility.Visible:Visibility.Collapsed;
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
        if(activeFilePane!=index)ReleaseInlinePreview();
        activeFilePane=index;SyncFileQuery(index,false);PersistFileSession();
        foreach(var (pane,i) in FilePanes.Select((p,i)=>(p,i)))
        {
            if(pane.Count!=null)pane.Count.Opacity=activeFilePane==i?1:.78;
            if(pane.Card!=null)pane.Card.BorderBrush=Brush(activeFilePane==i?WorkspaceAccent:border);
            if(pane.SelectButton!=null){
                bool selected=activeFilePane==i;
                pane.SelectButton.Background=Brush(selected?WorkspacePrimaryFill:elevated);
                pane.SelectButton.Foreground=Brush(selected?OnFill(WorkspacePrimaryFill):fg);
                pane.SelectButton.BorderBrush=Brush(selected?WorkspacePrimaryFill:border);
            }
        }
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
        ReleaseInlinePreview();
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
            current.Path=result.Path;current.AppliedQuery=filter;current.Listing=result;current.Restored=false;PersistFileSession();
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
                if(current.Restored&&!closed&&ReferenceEquals(pane.Current,current)){
                    current.Restored=false;current.Query=current.AppliedQuery="";
                    current.Path=FileDefaultPath(index==0?Environment.SpecialFolder.UserProfile:Environment.SpecialFolder.MyDocuments);
                    current.Status=L("Saved folder unavailable; returning to the default location.","المجلد المحفوظ غير متاح؛ العودة إلى الموقع الافتراضي.");
                    if(!string.Equals(current.Path,old,StringComparison.OrdinalIgnoreCase)){
                        // Schedule after this read's final cleanup, so generations
                        // never overwrite the replacement request.
                        DispatcherQueue.TryEnqueue(async ()=>{if(!closed&&vm.Page=="files"&&ReferenceEquals(pane.Current,current)&&current.Generation==generation){await ReadFilePane(index,current.Path,"",FileNav.Refresh);if(!closed&&vm.Page=="files"&&ReferenceEquals(pane.Current,current))Draw();}});
                    }
                }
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
        ReleaseInlinePreview();pane.Current.Load?.Cancel();
        pane.Tabs.Add(new(pane.Current.Path));pane.Index=pane.Tabs.Count-1;
        ActivateFilePane(index);Draw();
    }
    void SwitchFileTab(int index,int tabIndex)
    {
        var pane=FilePanes[index];
        ReleaseInlinePreview();pane.Current.Load?.Cancel();pane.Index=tabIndex;
        ActivateFilePane(index);Draw();
    }
    void CloseFileTab(int index)
    {
        var pane=FilePanes[index];if(pane.Tabs.Count<=1)return;
        ReleaseInlinePreview();pane.Current.Load?.Cancel();pane.Tabs.RemoveAt(pane.Index);pane.Index=Math.Min(pane.Index,pane.Tabs.Count-1);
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
        var pane=FilePanes[index];var tab=pane.Current;var selected=tab.Selection;
        if(selected==null||selected.Link||tab.Loading||pane.PreviewContent==null)return;
        ReleaseInlinePreview();var panel=pane.PreviewContent;
        using var cts=new CancellationTokenSource();filePreview=cts;
        var heading=Row(8);heading.Children.Add(Txt(selected.Name,16,true));
        var closePreview=FileButton(L("Close preview","إغلاق المعاينة"),ReleaseInlinePreview);AutomationProperties.SetAutomationId(closePreview,"Ouzen.Files.CloseInlinePreview");heading.Children.Add(closePreview);
        panel.Children.Add(heading);panel.Children.Add(Hint(selected.Path));
        var detail=Stack(8);panel.Children.Add(detail);panel.Visibility=Visibility.Visible;
        var status=Hint(L("Loading preview…","جارٍ تحميل المعاينة…"));AutomationProperties.SetAutomationId(status,"Ouzen.Files.InlinePreviewStatus");detail.Children.Add(status);
        bool Current()=>!closed&&vm.Page=="files"&&!cts.IsCancellationRequested&&ReferenceEquals(pane.PreviewContent,panel)&&
            ReferenceEquals(pane.Current,tab)&&tab.Selection?.Path==selected.Path;
        try{
            if(selected.Directory){
                await Task.Run(()=>LocalFileManager.RequireSelection(selected),cts.Token);
                if(!Current())return;
                status.Text=L("Folder · open to browse its contents.","مجلد · افتحه لتصفّح محتوياته.");
                return;
            }
            if(LocalFileManager.TextSupported(selected.Path)){
                string text=await LocalFileManager.TextPreviewAsync(await Task.Run(()=>LocalFileManager.RequireSelection(selected),cts.Token),cts.Token);
                if(!Current())return;
                var field=new TextBox{Text=text,IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=200,
                    FontFamily=new FontFamily("Consolas"),HorizontalAlignment=HorizontalAlignment.Stretch};
                AutomationProperties.SetAutomationId(field,"Ouzen.Files.InlineText");detail.Children.Add(field);
                status.Text=L("Read-only text preview.","معاينة نصية للقراءة فقط.");
            }else if(LocalFileManager.ImageSupported(selected.Path)){
                await LocalFileManager.ValidatePreviewAsync(selected.Path,LocalFileManager.ImagePreviewLimit,cts.Token);
                var bitmap=await ReadFileThumbnail(selected,cts.Token);
                if(!Current())return;
                var preview=new Image{Source=bitmap,Stretch=Stretch.Uniform,MaxHeight=260};
                AutomationProperties.SetAutomationId(preview,"Ouzen.Files.InlineImage");AutomationProperties.SetName(preview,selected.Name);detail.Children.Add(preview);
                status.Text=L("Local image preview.","معاينة صورة محلية.");
            }else if(LocalFileManager.PdfSupported(selected.Path)){
                string path=await LocalFileManager.ValidatePreviewAsync(await Task.Run(()=>LocalFileManager.RequireSelection(selected),cts.Token),24*1024*1024,cts.Token);
                var file=await StorageFile.GetFileFromPathAsync(path);
                var document=await PdfDocument.LoadFromFileAsync(file);
                if(!Current())return;
                if(document.PageCount==0)throw new IOException(L("PDF has no pages.","ملف PDF لا يحتوي صفحات."));
                using var page=document.GetPage(0);
                using var stream=new InMemoryRandomAccessStream();
                await page.RenderToStreamAsync(stream,new PdfPageRenderOptions{DestinationWidth=800});
                stream.Seek(0);var bitmap=new BitmapImage{DecodePixelWidth=800};await bitmap.SetSourceAsync(stream);
                if(!Current())return;
                detail.Children.Add(new Image{Source=bitmap,Stretch=Stretch.Uniform,MaxHeight=260});
                status.Text=L($"First page of {document.PageCount}",$"الصفحة الأولى من {document.PageCount}");
            }else if(LocalFileManager.VideoPreviewSupported(selected.Path)){
                string path=await LocalFileManager.ValidatePreviewAsync(await Task.Run(()=>LocalFileManager.RequireSelection(selected),cts.Token),512L*1024*1024,cts.Token);
                var file=await StorageFile.GetFileFromPathAsync(path);if(!Current())return;
                var player=new MediaPlayer{IsMuted=true,AutoPlay=false,IsLoopingEnabled=false};
                fileVideoPlayer=player;fileVideoSource=MediaSource.CreateFromStorageFile(file);
                var element=new MediaPlayerElement{Height=210,AreTransportControlsEnabled=false,AutoPlay=false};
                fileVideoElement=element;element.SetMediaPlayer(player);player.Source=fileVideoSource;
                player.MediaFailed+=(_,_)=>DispatcherQueue.TryEnqueue(()=>{if(ReferenceEquals(fileVideoPlayer,player))status.Text=L("Windows could not play this format or codec.","تعذّر تشغيل الملف بهذا التنسيق أو الترميز في ويندوز.");});
                player.PlaybackSession.PlaybackStateChanged+=(session,_)=>{
                    var state=session.PlaybackState;
                    DispatcherQueue.TryEnqueue(()=>{if(ReferenceEquals(fileVideoPlayer,player)&&state==MediaPlaybackState.Playing&&player.IsMuted)
                        status.Text=L("Playing silently.","جارٍ التشغيل الصامت.");});
                };
                detail.Children.Add(element);
                var play=FileButton(L("Play silently","تشغيل صامت"),()=>{if(ReferenceEquals(fileVideoPlayer,player)){player.IsMuted=true;player.Play();}});
                var pause=FileButton(L("Pause","إيقاف مؤقت"),()=>{if(ReferenceEquals(fileVideoPlayer,player))player.Pause();});
                AutomationProperties.SetAutomationId(play,"Ouzen.Files.VideoPlay");AutomationProperties.SetAutomationId(pause,"Ouzen.Files.VideoPause");detail.Children.Add(Strip(play,pause));
                status.Text=L("Local video preview is silent. Press Play to start.","معاينة فيديو محلية صامتة. اضغط تشغيل للبدء.");
            }else{
                await Task.Run(()=>LocalFileManager.RequireSelection(selected),cts.Token);
                if(!Current())return;
                status.Text=L("No built-in preview for this format. Open it in its Windows app if desired.","لا توجد معاينة مدمجة لهذا التنسيق. يمكنك فتحه بتطبيق ويندوز المختص.");
            }
        }catch(OperationCanceledException){}
        catch(Exception error){if(Current())status.Text=L("Preview unavailable: ","المعاينة غير متاحة: ")+error.Message;}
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
            var progress=BeginTransfer();
            try{
                var result=move?await LocalFileManager.MoveAsync(selected,parent,selected.Name,ct,progress):await LocalFileManager.CopyAsync(selected,parent,ct,progress);
                if(move)fileUndo=result.Undo;
                return (move?L("Moved to: ","تم النقل إلى: "):L("Copied to: ","تم النسخ إلى: "))+result.Destination;
            }finally{EndTransfer();}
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

    string FileEntryDetails(LocalFileManager.Entry entry)=>FileEntryDetails(entry,LocalFileManager.LabelFor(fileLabels,entry));
    string FileEntryDetails(LocalFileManager.Entry entry,string? color)
    {
        if(entry.Link)return L("Linked / cloud placeholder","رابط / ملف سحابي وهمي");
        string size=entry.Directory?L("Folder","مجلد"):entry.Bytes is long bytes?FormatFileSize(bytes):L("Unknown","غير معروف");
        return size+"   ·   "+entry.LastWriteUtc.ToLocalTime().ToString("g")+(color is null?"":"   ·   "+FileLabelTitle(color));
    }
    string FormatFileSize(long bytes)
    {
        if(bytes<1024)return bytes.ToString("N0")+L(" B"," بايت");
        if(bytes<1048576)return (bytes/1024d).ToString("N1")+L(" KiB"," كيبيبايت");
        if(bytes<1073741824)return (bytes/1048576d).ToString("N1")+L(" MiB"," ميبيبايت");
        return (bytes/1073741824d).ToString("N1")+L(" GiB"," جيبيبايت");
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
        if(pane.LoadingIndicator!=null){pane.LoadingIndicator.IsActive=current.Loading;pane.LoadingIndicator.Visibility=current.Loading?Visibility.Visible:Visibility.Collapsed;}
        if(pane.CancelRead!=null){pane.CancelRead.IsEnabled=current.Loading;pane.CancelRead.Visibility=current.Loading?Visibility.Visible:Visibility.Collapsed;}
        if(pane.EmptyHint!=null){
            bool empty=!current.Loading&&(current.Listing==null||current.Listing.Entries.Length==0);
            pane.EmptyHint.Text=current.Listing==null?L("No folder loaded","لم يُحمّل مجلد"):current.Query.Length>0||current.Advanced.Active?L("No matching items","لا توجد نتائج مطابقة"):L("This folder is empty","هذا المجلد فارغ");
            pane.EmptyHint.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
        }
        if(current.Loading||current.Listing==null){UpdateFileSelectionHint(index);return;}
        if(!ReferenceEquals(pane.RowsListing,current.Listing)||!ReferenceEquals(pane.RowsLabels,fileLabels)||
            pane.RowsSort!=current.Sort||pane.RowsDescending!=current.Descending||pane.RowsArabic!=Ar){
            var labels=LocalFileManager.IndexLabels(fileLabels);
            var sorted=LocalFileManager.OrderListing(current.Listing,current.Sort,current.Descending);
            pane.Rows=sorted.Select(e=>{
                string? color=LocalFileManager.LabelFor(labels,e);
                return new FileRow(e.Link?"\uE71B":e.Directory?"\uE8B7":"\uE8A5",e.Name,FileEntryDetails(e,color),e,FileLabelBrush(color));
            }).ToArray();
            pane.RowsListing=current.Listing;pane.RowsLabels=fileLabels;
            pane.RowsSort=current.Sort;pane.RowsDescending=current.Descending;pane.RowsArabic=Ar;
        }
        var selected=pane.Rows.FirstOrDefault(r=>r.Entry.Path==current.Selection?.Path);
        // Reusing the same ItemsSource preserves realized containers and scroll
        // position. A new listing/sort is the only reason to replace it.
        if(!ReferenceEquals(pane.List.ItemsSource,pane.Rows)||!ReferenceEquals(pane.List.SelectedItem,selected)){
            pane.UpdatingRows=true;
            try{
                if(!ReferenceEquals(pane.List.ItemsSource,pane.Rows))pane.List.ItemsSource=pane.Rows;
                if(!ReferenceEquals(pane.List.SelectedItem,selected))pane.List.SelectedItem=selected;
            }finally{pane.UpdatingRows=false;}
        }
        current.Selection=selected?.Entry;
        UpdateFileSelectionHint(index);
    }
    void UpdateFileSelectionHint(int index)
    {
        var pane=FilePanes[index];var current=pane.Current;
        if(pane.SelectionHint==null)return;
        pane.SelectionHint.Text=current.Loading?L("Reading folder…","جارٍ قراءة المجلد…"):current.Selection is {} item
            ? L("Selected: ","المحدد: ")+item.Name
            : L("Select an item to open, preview or manage.","حدّد عنصرًا لفتحه أو معاينته أو إدارته.");
        ToolTipService.SetToolTip(pane.SelectionHint,pane.SelectionHint.Text);
    }
    Button FileButton(string title,Action action,bool primary=false,string? glyph=null)
    {
        var button=Act(title,action,primary,glyph);button.MinHeight=38;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button,title);
        return button;
    }
    // Wrap command labels instead of forcing the user to horizontally scroll
    // past actions. Keep accessible names and existing UIA ids unchanged.
    Button FileCommand(Button button,string? glyph=null,bool primary=false)
    {
        string title=Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(button);
        string ink=primary?OnFill(WorkspacePrimaryFill):fg;
        var label=Txt(title,12,true,ink,true);
        label.HorizontalAlignment=HorizontalAlignment.Center;
        label.TextAlignment=TextAlignment.Center;
        if(glyph!=null){
            var row=new Grid{ColumnSpacing=5,FlowDirection=Reading};
            row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            var icon=Glyph(glyph,15);icon.Foreground=Brush(ink);icon.VerticalAlignment=VerticalAlignment.Center;
            row.Children.Add(icon);Grid.SetColumn(label,1);row.Children.Add(label);
            label.VerticalAlignment=VerticalAlignment.Center;button.Content=row;
        } else button.Content=label;
        button.HorizontalAlignment=HorizontalAlignment.Stretch;
        button.VerticalAlignment=VerticalAlignment.Stretch;
        button.Padding=new Thickness(8,4,8,4);
        button.MinHeight=34;
        Tip(button,title);
        return button;
    }
    Button FileNavIcon(string title,string glyph,Action action)
    {
        var button=FileButton(title,action);
        var icon=Glyph(glyph,16);icon.FlowDirection=FlowDirection.LeftToRight;button.Content=icon;button.Width=34;button.MinHeight=34;button.Padding=new Thickness(0);
        Tip(button,title);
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
        ReleaseInlinePreview();
        var state=FilePanes;
        if(!filePinsLoaded)_=LoadFilePins();
        ActivateFilePane(activeFilePane);
        // The page's existing main heading already identifies this workspace.
        // Keep the controls together so file rows appear higher on the screen.
        var top=Stack(5);
        items.Children.Add(Box(top,8));
        var mode=FileButton(fileDual?L("Single pane","جزء واحد"):L("Dual pane","جزءان"),()=>{
            fileDual=!fileDual;
            if(!fileDual){state[1].Current.Load?.Cancel();activeFilePane=0;}
            ActivateFilePane(activeFilePane);Draw();
        },true,"\uE89F");
        var choose=FileButton(L("Choose folder","اختر مجلدًا"),()=>_=ChooseFileFolder(activeFilePane));
        var refresh=FileButton(L("Refresh folders","تحديث المجلدات"),()=>_=ReloadFilePanes());
        fileUndoButton=FileButton(L("Undo last file move","تراجع عن آخر نقل ملف"),()=>_=FileUndoAsync());
        fileCancel=FileButton(L("Cancel operation","إلغاء العملية"),()=>fileOperation?.Cancel());
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(fileUndoButton,"Ouzen.Files.Undo");
        AutomationProperties.SetAutomationId(fileCancel,"Ouzen.Files.CancelTransfer");
        fileBatchUndoButton=FileButton(L("Undo batch rename","تراجع عن إعادة التسمية الجماعية"),()=>_=UndoFileBatchAsync());
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(fileBatchUndoButton,"Ouzen.Files.BatchUndo");
        top.Children.Add(Across(new UIElement[]{FileCommand(mode,"\uE89F",true),FileCommand(choose,"\uE8B7"),FileCommand(refresh,"\uE72C")},
            CanvasWidth>=560?3:2,6));
        fileOperationActions=Across(new UIElement[]{FileCommand(fileUndoButton,"\uE7A7"),FileCommand(fileBatchUndoButton,"\uE7A7"),FileCommand(fileCancel,"\uE711")},
            CanvasWidth>=560?3:2,6);
        top.Children.Add(fileOperationActions);
        RefreshFileCommandAvailability();
        fileOperationStatus=Hint(fileStatus);
        fileOperationStatus.Visibility=string.IsNullOrEmpty(fileStatus)?Visibility.Collapsed:Visibility.Visible;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(fileOperationStatus,"Ouzen.Files.Status");top.Children.Add(fileOperationStatus);
        transferBar=new ProgressBar{Minimum=0,Maximum=100};AutomationProperties.SetAutomationId(transferBar,"Ouzen.Files.TransferProgress");top.Children.Add(transferBar);RenderTransfer();
        var pins=Stack(4);top.Children.Add(pins);
        var quickPaths=new[]{(L("Home folder","مجلد المستخدم"),Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
            (L("Desktop","سطح المكتب"),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)),
            (L("Documents","المستندات"),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
            (L("Downloads","التنزيلات"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")),
            (L("Pictures","الصور"),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures))};
        var chips=new List<UIElement>();
        foreach(var (caption,path) in quickPaths)
            if(!string.IsNullOrWhiteSpace(path)){
                var location=FileButton(caption,()=>_=ReadFilePane(activeFilePane,path));
                location.MinHeight=32;location.Padding=new Thickness(10,3,10,3);chips.Add(location);
            }
        var quickLocations=Strip(chips.ToArray());
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(quickLocations,L("Quick locations","أماكن سريعة"));
        pins.Children.Add(quickLocations);
        var saved=new List<UIElement>();
        foreach(string drive in fileDrives)
            saved.Add(FileButton(drive,()=>_=ReadFilePane(activeFilePane,drive),false,"\uE977"));
        foreach(string path in filePins){
            var pin=FileButton(FileBaseName(path),()=>_=ReadFilePane(activeFilePane,path),false,"\uE718");
            pin.MaxWidth=230;Tip(pin,path);Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(pin,FileBaseName(path));saved.Add(pin);
        }
        var locations=Stack(7);
        if(saved.Count>0)locations.Children.Add(Strip(saved.ToArray()));
        locations.Children.Add(Strip(FileButton(L("Pin current folder","تثبيت المجلد الحالي"),()=>_=ChangeFilePins(CurrentFilePane.Current.Path,true)),
            FileButton(L("Unpin current folder","إلغاء تثبيت المجلد الحالي"),()=>_=ChangeFilePins(CurrentFilePane.Current.Path,false))));
        var locationDetails=new Expander{Header=L("Drives & pinned folders","الأقراص والمجلدات المثبتة"),Content=locations,
            IsExpanded=fileLocationsExpanded,HorizontalAlignment=HorizontalAlignment.Stretch};
        locationDetails.Expanding+=(_,_)=>fileLocationsExpanded=true;
        locationDetails.Collapsed+=(_,_)=>fileLocationsExpanded=false;
        pins.Children.Add(locationDetails);
        var panes=new Grid{ColumnSpacing=10,RowSpacing=10,FlowDirection=Reading};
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
        double paneWidth=fileDual&&CanvasWidth>740?(CanvasWidth-12)/2:CanvasWidth;
        var content=Stack(5);content.FlowDirection=Reading;
        var title=Row(6);title.FlowDirection=Reading;
        var select=FileButton(index==0?L("Pane 1","الجزء الأول"):L("Pane 2","الجزء الثاني"),()=>ActivateFilePane(index),activeFilePane==index);
        pane.SelectButton=select;title.Children.Add(select);pane.Count=Hint("");title.Children.Add(pane.Count);
        pane.LoadingIndicator=new ProgressRing{Width=19,Height=19,IsActive=false,Visibility=Visibility.Collapsed};title.Children.Add(pane.LoadingIndicator);
        var tabs=new List<UIElement>();
        for(int t=0;t<pane.Tabs.Count;t++){
            int k=t;var tab=FileButton(FileBaseName(pane.Tabs[t].Path),()=>SwitchFileTab(index,k),t==pane.Index);
            tab.MaxWidth=190;Tip(tab,pane.Tabs[t].Path);tabs.Add(tab);
        }
        var newTab=FileNavIcon(L("New tab","تبويب جديد"),"\uE710",()=>NewFileTab(index));Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(newTab,L("New tab","تبويب جديد"));Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(newTab,"Ouzen.Files.NewTab"+(index+1));tabs.Add(newTab);
        if(pane.Tabs.Count>1)tabs.Add(FileButton(L("Close tab","إغلاق التبويب"),()=>CloseFileTab(index)));
        var tabStrip=Strip(tabs.ToArray());
        if(paneWidth>=540){
            var paneHeading=new Grid{ColumnSpacing=10};
            paneHeading.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            paneHeading.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            paneHeading.Children.Add(title);Grid.SetColumn(tabStrip,1);paneHeading.Children.Add(tabStrip);
            content.Children.Add(paneHeading);
        }else{content.Children.Add(title);content.Children.Add(tabStrip);}
        var back=FileNavIcon(L("Back","رجوع"),Ar?"\uE72A":"\uE72B",()=>{if(current.Back.Count>0)_=ReadFilePane(index,current.Back.Peek(),"",FileNav.Back);});back.IsEnabled=current.Back.Count>0;
        var next=FileNavIcon(L("Forward","تقدّم"),Ar?"\uE72B":"\uE72A",()=>{if(current.Forward.Count>0)_=ReadFilePane(index,current.Forward.Peek(),"",FileNav.Forward);});next.IsEnabled=current.Forward.Count>0;
        var up=FileNavIcon(L("Up","أعلى"),"\uE70E",()=>{if(Path.GetDirectoryName(current.Path) is string parent)_=ReadFilePane(index,parent);});
        pane.CancelRead=FileNavIcon(L("Cancel reading","إلغاء القراءة"),"\uE711",()=>current.Load?.Cancel());
        pane.CancelRead.Visibility=current.Loading?Visibility.Visible:Visibility.Collapsed;
        var navTools=Strip(back,next,up,pane.CancelRead,
            FileNavIcon(L("Open folder in Explorer","فتح المجلد في مستكشف ويندوز"),"\uE8A7",()=>_=OpenFolderInWindows(index)));
        // Actual breadcrumb buttons navigate to any ancestor; address box entry is explicit.
        var crumbs=new List<UIElement>();string? cursor=current.Path;
        var ancestry=new Stack<string>();
        while(!string.IsNullOrWhiteSpace(cursor)&&ancestry.Count<24){ancestry.Push(cursor);cursor=Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(cursor));}
        foreach(string ancestor in ancestry){
            var crumb=FileButton(FileBaseName(ancestor),()=>_=ReadFilePane(index,ancestor));
            crumb.Padding=new Thickness(9,2,9,2);crumb.MinHeight=30;crumb.MaxWidth=190;
            ToolTipService.SetToolTip(crumb,ancestor);crumbs.Add(crumb);
        }
        var breadcrumbs=Strip(crumbs.ToArray());
        var address=new TextBox{Text=current.Path,FontFamily=InterfaceFont,Background=Brush(elevated,light?(byte)245:(byte)215),Foreground=Brush(fg),BorderBrush=Brush(border),CornerRadius=new CornerRadius(14),PlaceholderText=L("Local folder path","مسار مجلد محلي"),FlowDirection=FlowDirection.LeftToRight};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(address,"Ouzen.Files.Address"+(index+1));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(address,L("Local folder path","مسار مجلد محلي"));
        pane.Address=address;
        address.KeyDown+=(_,e)=>{if(e.Key==VirtualKey.Enter){e.Handled=true;ActivateFilePane(index);_=ReadFilePane(index,address.Text);}};
        var addressGrid=new Grid{ColumnSpacing=6};addressGrid.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});addressGrid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        addressGrid.Children.Add(address);
        var go=FileButton(L("Go","انتقال"),()=>{ActivateFilePane(index);_=ReadFilePane(index,address.Text);});Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(go,"Ouzen.Files.Go"+(index+1));Grid.SetColumn(go,1);addressGrid.Children.Add(go);
        if(paneWidth>=640){
            var navigation=new Grid{ColumnSpacing=7};
            navigation.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            navigation.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            navigation.Children.Add(navTools);Grid.SetColumn(addressGrid,1);navigation.Children.Add(addressGrid);
            content.Children.Add(navigation);
        }else{content.Children.Add(navTools);content.Children.Add(addressGrid);}
        content.Children.Add(breadcrumbs);
        var filter=new TextBox{Text=current.Query,FontFamily=InterfaceFont,Background=Brush(elevated,light?(byte)245:(byte)215),Foreground=Brush(fg),BorderBrush=Brush(border),CornerRadius=new CornerRadius(14),PlaceholderText=L("Filter names in this folder","تصفية الأسماء في هذا المجلد")};
        pane.FilterInput=filter;
        filter.KeyDown+=(_,e)=>{if(e.Key==VirtualKey.Enter){e.Handled=true;ApplyFileFilter(index,filter.Text);}};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(filter,"Ouzen.Files.FilterText"+(index+1));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(filter,L("Filter names","تصفية الأسماء"));
        var filterGrid=new Grid{ColumnSpacing=6};filterGrid.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});filterGrid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        filterGrid.Children.Add(filter);
        var apply=FileButton(L("Filter","تصفية"),()=>ApplyFileFilter(index,filter.Text));Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(apply,"Ouzen.Files.Filter"+(index+1));Grid.SetColumn(apply,1);filterGrid.Children.Add(apply);
        var sort=new ComboBox{ItemsSource=Ar?new[]{"الاسم","تاريخ التعديل","الحجم"}:new[]{"Name","Modified","Size"},SelectedIndex=current.Sort,MinWidth=136};
        sort.SelectionChanged+=(_,_)=>{if(sort.SelectedIndex>=0){current.Sort=sort.SelectedIndex;PersistFileSession();RenderFilePane(index);}};
        var order=FileButton(current.Descending?L("Descending","تنازلي"):L("Ascending","تصاعدي"),()=>{
            current.Descending=!current.Descending;PersistFileSession();Draw();
        });
        var sortStrip=Strip(sort,order);
        if(paneWidth>=680){
            var filterBar=new Grid{ColumnSpacing=7};
            filterBar.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            filterBar.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            filterBar.Children.Add(filterGrid);Grid.SetColumn(sortStrip,1);filterBar.Children.Add(sortStrip);
            content.Children.Add(filterBar);
        }else{content.Children.Add(filterGrid);content.Children.Add(sortStrip);}
        var advancedFilter=BuildAdvancedFileFilter(index,current,filter);
        content.Children.Add(advancedFilter);
        var list=new ListView{Height=Math.Clamp(root.ActualHeight-420,200,520),SelectionMode=ListViewSelectionMode.Single,
            ItemTemplate=(DataTemplate)XamlReader.Load(FileRowXaml),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(list,"Ouzen.Files.Pane"+(index+1));
        pane.List=list;
        list.ContainerContentChanging+=(_,args)=>{
            if(args.ItemContainer is {} item&&args.Item is FileRow file)
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(item,file.Name);
        };
        list.SelectionChanged+=(_,_)=>{
            if(pane.UpdatingRows||!ReferenceEquals(pane.List,list)||!ReferenceEquals(pane.Current,current))return;
            var next=(list.SelectedItem as FileRow)?.Entry;
            if(next?.Path!=current.Selection?.Path)ReleaseInlinePreview();
            current.Selection=next;UpdateFileSelectionHint(index);
        };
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
        var listBody=new Grid{MinHeight=list.Height};
        listBody.Children.Add(list);
        pane.EmptyHint=Hint("");pane.EmptyHint.HorizontalAlignment=HorizontalAlignment.Center;
        pane.EmptyHint.VerticalAlignment=VerticalAlignment.Center;pane.EmptyHint.IsHitTestVisible=false;
        pane.EmptyHint.Visibility=Visibility.Collapsed;listBody.Children.Add(pane.EmptyHint);
        content.Children.Add(new Border{Background=Brush(surface,light?(byte)238:(byte)214),BorderBrush=Brush(border,195),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(16),Padding=new Thickness(4),Child=listBody});
        pane.Status=Hint("");Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(pane.Status,"Ouzen.Files.ListStatus"+(index+1));
        content.Children.Add(pane.Status);
        pane.SelectionHint=Hint("");pane.SelectionHint.TextTrimming=TextTrimming.CharacterEllipsis;
        pane.SelectionHint.TextWrapping=TextWrapping.NoWrap;
        content.Children.Add(pane.SelectionHint);
        pane.PreviewContent=Stack(8);pane.PreviewContent.Visibility=Visibility.Collapsed;AutomationProperties.SetAutomationId(pane.PreviewContent,"Ouzen.Files.InlinePreview"+(index+1));content.Children.Add(pane.PreviewContent);
        int actionColumns=paneWidth>=920?5:paneWidth>=620?4:paneWidth>=440?3:2;
        content.Children.Add(Across(new UIElement[]{
            FileCommand(FileButton(L("Open","فتح"),()=>_=OpenFileSelection(index),true),"\uE8A7",true),
            FileCommand(FilePaneAction(index,"Preview",L("Preview","معاينة"),()=>_=PreviewFileSelection(index)),"\uE890"),
            FileCommand(FilePaneAction(index,"Copy",L("Copy","نسخ"),()=>_=TransferFileSelection(index,false)),"\uE8C8"),
            FileCommand(FilePaneAction(index,"Move",L("Move","نقل"),()=>_=TransferFileSelection(index,true)),"\uE7C0"),
            FileCommand(FilePaneAction(index,"Rename",L("Rename","إعادة تسمية"),()=>_=RenameFileSelection(index)),"\uE8AC"),
            FileCommand(FilePaneAction(index,"BatchRename",L("Batch rename","إعادة تسمية جماعية"),()=>_=OpenFileBatchRename(index)),"\uE8D4"),
            FileCommand(FilePaneAction(index,"Recycle",L("Recycle file","إرسال الملف للسلة"),()=>_=RecycleFileSelection(index)),"\uE74D"),
            FileCommand(FileButton(L("New folder","مجلد جديد"),()=>_=CreateFileFolder(index)),"\uE8F4"),
            FileCommand(FilePaneAction(index,"Duplicates",L("Find duplicates","بحث عن التكرار"),()=>_=OpenDuplicateReview(index)),"\uE8B7"),
            FileCommand(FilePaneAction(index,"Label",L("Color label","تصنيف لوني"),()=>_=ChangeFileLabel(index)),"\uE8EC")
        },actionColumns,6));
        RenderFilePane(index);
        pane.Card=Box(content,9);
        pane.Card.BorderBrush=Brush(activeFilePane==index?WorkspaceAccent:border);
        return pane.Card;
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
