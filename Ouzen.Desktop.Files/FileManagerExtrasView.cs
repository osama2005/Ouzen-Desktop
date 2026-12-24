using Microsoft.UI.Xaml.Automation;
using Ouzen.Files;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Graphics.Imaging;

namespace Ouzen;

internal sealed partial class MainWindow
{
    string FileSessionPath=>Path.Combine(Library.Root,"FileManager","session.json");
    string FileLabelsPath=>Path.Combine(Library.Root,"FileManager","labels.json");
    LocalFileManager.FileLabel[] fileLabels=[];
    bool fileLabelsLoaded;
    string? lastSavedFileSession;
    FilePane[] RestoreFilePanes()
    {
        var panes=new FilePane[]{new(FileDefaultPath(Environment.SpecialFolder.UserProfile)),new(FileDefaultPath(Environment.SpecialFolder.MyDocuments))};
        if(LocalFileManager.LoadSession(FileSessionPath) is {} session){
            for(int i=0;i<panes.Length;i++){
                var pane=panes[i];var saved=session.Panes[i];pane.Tabs.Clear();
                foreach(var tab in saved.Tabs){
                    // The bounded async read below revalidates availability; no
                    // stored preview contents or selected file are reopened.
                    pane.Tabs.Add(new(tab.Path){Query=tab.Query,AppliedQuery=tab.Query,Sort=tab.Sort,Descending=tab.Descending,Restored=true});
                }
                pane.Index=saved.Index;
            }
            fileDual=session.Dual;activeFilePane=session.Active;
        }
        if(!fileLabelsLoaded){fileLabels=LocalFileManager.LoadLabels(FileLabelsPath);fileLabelsLoaded=true;}
        return panes;
    }
    void PersistFileSession()
    {
        if(filePanes is null)return;
        try{
            var panes=filePanes.Select(p=>new LocalFileManager.SavedPane(
                p.Tabs.Select(t=>new LocalFileManager.SavedTab(t.Path,t.AppliedQuery.Length>256?t.AppliedQuery[..256]:t.AppliedQuery,t.Sort,t.Descending)).ToArray(),p.Index)).ToArray();
            var snapshot=new LocalFileManager.FileSession(1,fileDual,activeFilePane,panes);
            string fingerprint=JsonSerializer.Serialize(snapshot);
            if(fingerprint==lastSavedFileSession)return;
            LocalFileManager.SaveSession(FileSessionPath,snapshot);lastSavedFileSession=fingerprint;
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    string FileLabelTitle(string color)=>color switch{
        "red"=>L("Red","أحمر"),"orange"=>L("Orange","برتقالي"),"yellow"=>L("Yellow","أصفر"),
        "green"=>L("Green","أخضر"),"blue"=>L("Blue","أزرق"),"purple"=>L("Purple","بنفسجي"),_=>""
    };
    Brush? FileLabelBrush(string? color)=>color switch{
        "red"=>Brush("#EF5A5A"),"orange"=>Brush("#F29341"),
        "yellow"=>Brush("#EBC340"),"green"=>Brush("#3CB176"),
        "blue"=>Brush("#5296F2"),"purple"=>Brush("#A86FE6"),_=>null
    };
    async Task ChangeFileLabel(int index)
    {
        var selected=FilePanes[index].Current.Selection;
        if(selected is null||selected.Link||fileBusy||modal)return;
        var colors=LocalFileManager.LabelColors;
        var choice=new ComboBox{ItemsSource=new[]{L("No label","بدون تصنيف")}.Concat(colors.Select(FileLabelTitle)).ToArray()};
        choice.SelectedIndex=Array.IndexOf(colors,LocalFileManager.LabelFor(fileLabels,selected))+1;
        AutomationProperties.SetAutomationId(choice,"Ouzen.Files.LabelChoice");
        var form=Stack(10);form.Children.Add(Hint(selected.Path));form.Children.Add(choice);
        form.Children.Add(Hint(L("Color labels are saved locally in Ouzen. They do not rename or modify files.","تُحفظ التصنيفات اللونية محليًا في أوزن، ولا تعدّل الملفات أو أسماءها.")));
        var dialog=new ContentDialog{XamlRoot=root.XamlRoot,Title=L("Color label","تصنيف لوني"),Content=form,
            PrimaryButtonText=L("Save","حفظ"),CloseButtonText=L("Cancel","إلغاء"),DefaultButton=ContentDialogButton.Close,
            FlowDirection=Reading,RequestedTheme=root.RequestedTheme};
        ContentDialogResult result;modal=true;
        try{result=await dialog.ShowAsync();}finally{modal=false;}
        if(result!=ContentDialogResult.Primary||closed||vm.Page!="files"||choice.SelectedIndex<0)return;
        string? color=choice.SelectedIndex==0?null:colors[choice.SelectedIndex-1];
        await FileOperationAsync(async ct=>{
            var labels=await Task.Run(()=>LocalFileManager.ChangeLabel(fileLabels,selected,color),ct);
            await Task.Run(()=>LocalFileManager.SaveLabels(FileLabelsPath,labels),ct);fileLabels=labels;
            return L("Local color label saved.","تم حفظ التصنيف اللوني المحلي.");
        });
    }
    sealed record DuplicateChoice(string Name,LocalFileManager.DuplicateMember Keep,LocalFileManager.DuplicateMember Remove);
    async Task OpenDuplicateReview(int index)
    {
        var tab=FilePanes[index].Current;
        if(fileBusy||modal||tab.Loading||tab.Listing is not {} listing)return;
        LocalFileManager.DuplicateReview? review=null;
        await FileOperationAsync(async ct=>{
            review=await LocalFileManager.FindDuplicatesAsync(listing.Path,listing.Entries,ct);
            return L("Duplicate scan completed; no files changed.","اكتمل فحص الملفات المكررة؛ لم تتغير أي ملفات.");
        });
        if(review is null||closed||vm.Page!="files"||!ReferenceEquals(FilePanes[index].Current,tab))return;
        var form=Stack(10);
        form.Children.Add(Hint(L($"Exact byte-content matches in this visible folder only. Checked {review.Considered}, skipped {review.Skipped}. Hard-linked aliases and files with alternate or unverified streams aren't offered as separate copies.",
            $"مطابقات محتوى الملفات في المجلد الظاهر فقط. فُحص {review.Considered} وتُجاوز {review.Skipped}. لا تُعرض الروابط الصلبة أو الملفات ذات التدفقات البديلة أو غير القابلة للتحقق كنسخ مستقلة.")));
        if(review.Limited||listing.Limited)form.Children.Add(Hint(L("Scan bounded: up to 256 candidates, 64 MiB each and 256 MiB total. Filter for a different subset if needed.",
            "الفحص محدود: حتى 256 ملفًا مرشحًا، 64 ميبيبايت للملف و256 ميبيبايت إجمالًا. استخدم التصفية لفحص مجموعة أخرى.")));
        if(review.Groups.Length==0){form.Children.Add(Hint(L("No verified duplicate groups in this scan.","لا توجد مجموعات تكرار مؤكدة في هذا الفحص.")));await Dialog(L("Duplicate review","مراجعة التكرار"),form,L("Close","إغلاق"));return;}
        var choices=review.Groups.SelectMany(g=>g.Members.Select((m,i)=>new DuplicateChoice(
            L("Recycle: ","للسلة: ")+m.Entry.Name+" ("+FormatFileSize(g.Bytes)+")\n"+L("Keep: ","احتفظ بـ: ")+g.Members[(i+1)%g.Members.Length].Entry.Name,
            g.Members[(i+1)%g.Members.Length],m))).ToArray();
        var list=new ListView{Height=260,SelectionMode=ListViewSelectionMode.Single,ItemsSource=choices,DisplayMemberPath="Name"};
        AutomationProperties.SetAutomationId(list,"Ouzen.Files.DuplicateReviewList");
        list.ContainerContentChanging+=(_,e)=>{if(e.ItemContainer is {} c&&e.Item is DuplicateChoice x)AutomationProperties.SetName(c,x.Name);};
        form.Children.Add(Hint(L("Choose only one file for recycling; the displayed other file stays. Nothing has been removed.","اختر ملفًا واحدًا فقط لإرساله للسلة؛ يبقى الملف الآخر الموضح. لم يُحذف أي ملف.")));
        form.Children.Add(list);
        var dialog=new ContentDialog{XamlRoot=root.XamlRoot,Title=L("Duplicate review","مراجعة التكرار"),Content=form,
            PrimaryButtonText=L("Review selected pair","مراجعة النسختين"),CloseButtonText=L("Cancel","إلغاء"),
            IsPrimaryButtonEnabled=false,DefaultButton=ContentDialogButton.Close,FlowDirection=Reading,RequestedTheme=root.RequestedTheme};
        list.SelectionChanged+=(_,_)=>dialog.IsPrimaryButtonEnabled=list.SelectedItem is DuplicateChoice;
        ContentDialogResult result;modal=true;
        try{result=await dialog.ShowAsync();}finally{modal=false;}
        if(result!=ContentDialogResult.Primary||list.SelectedItem is not DuplicateChoice choice||closed||vm.Page!="files")return;
        if(!await Confirm(L("Keep this copy:\n","احتفظ بهذه النسخة:\n")+choice.Keep.Entry.Path+"\n"+L("Recycle this exact verified duplicate through Windows?\n","إرسال هذه النسخة المطابقة المحددة إلى سلة ويندوز؟\n")+choice.Remove.Entry.Path))return;
        await FileOperationAsync(async ct=>{
            string exact=await LocalFileManager.VerifyDuplicateRecycleAsync(choice.Keep,choice.Remove,ct);
            await RecycleFile.SendAsync(exact,hwnd);
            return L("Reviewed duplicate recycled; the other copy was kept.","أُرسلت النسخة المكررة المحددة للسلة؛ بقيت النسخة الأخرى.");
        },false);
    }

    ProgressBar? transferBar;
    LocalFileManager.TransferProgress? currentTransfer;
    int transferGeneration;
    void RenderTransfer()
    {
        if(transferBar==null)return;
        var v=currentTransfer;transferBar.Visibility=v is null?Visibility.Collapsed:Visibility.Visible;
        transferBar.IsIndeterminate=v is not null&&(v.Phase!="copy"||v.CurrentTotal is null or <=0);
        if(v?.CurrentTotal is >0)transferBar.Value=Math.Clamp(100d*v.Bytes/v.CurrentTotal.Value,0,100);
    }
    sealed class TransferReporter(Action<LocalFileManager.TransferProgress> post):IProgress<LocalFileManager.TransferProgress>
    {
        long last;
        string? phase;
        public void Report(LocalFileManager.TransferProgress v)
        {
            long now=Environment.TickCount64;
            // File tree copy may enumerate thousands of very small items. Bound
            // dispatch work across all files, not only per CopyFileEx callback.
            if(v.Phase==phase&&now-last<100)return;
            last=now;phase=v.Phase;post(v);
        }
    }
    IProgress<LocalFileManager.TransferProgress> BeginTransfer()
    {
        int gen=++transferGeneration;
        currentTransfer=new("verify","",0,null,0);RenderTransfer();
        return new TransferReporter(v=>DispatcherQueue.TryEnqueue(()=>{
            if(closed||gen!=transferGeneration||!fileBusy)return;
            currentTransfer=v;RenderTransfer();
            var text=v.Phase switch{
                "verify"=>L("Checking source and destination…","جارٍ فحص المصدر والوجهة…"),
                "commit"=>L("Committing without overwrite…","جارٍ الإنهاء دون استبدال…"),
                _=>L("Copying: ","جارٍ النسخ: ")+v.Name+" · "+FormatFileSize(v.Bytes)+
                    (v.CurrentTotal is >0?" / "+FormatFileSize(v.CurrentTotal.Value):" · "+L($"{v.Files} files complete",$"{v.Files} ملفات مكتملة"))
            };
            UpdateFileOperation(text);
        }));
    }
    void EndTransfer(){++transferGeneration;currentTransfer=null;RenderTransfer();}

    // On-demand previews only; decoded images bounded to 800 x 600, cache
    // at most 8 exact content-keyed entries, session memory only.
    readonly Dictionary<LocalFileManager.PreviewCacheKey,BitmapImage> fileThumbs=new();
    readonly Queue<LocalFileManager.PreviewCacheKey> fileThumbOrder=new();
    MediaPlayer? fileVideoPlayer;
    MediaPlayerElement? fileVideoElement;
    MediaSource? fileVideoSource;
    void ReleaseInlinePreview()
    {
        filePreview?.Cancel();
        if(fileVideoPlayer!=null){
            fileVideoPlayer.Pause();fileVideoElement?.SetMediaPlayer(null);fileVideoPlayer.Source=null;
            fileVideoSource?.Dispose();fileVideoPlayer.Dispose();
        }
        fileVideoPlayer=null;fileVideoSource=null;fileVideoElement=null;
        if(filePanes!=null)foreach(var p in filePanes)if(p.PreviewContent!=null){
            p.PreviewContent.Children.Clear();p.PreviewContent.Visibility=Visibility.Collapsed;
        }
    }
    async Task<BitmapImage> ReadFileThumbnail(LocalFileManager.Entry entry,CancellationToken token)
    {
        var key=await LocalFileManager.PreviewKeyAsync(entry,token);token.ThrowIfCancellationRequested();
        if(key.Bytes>LocalFileManager.ImagePreviewLimit)throw new IOException("The image exceeds the preview size limit.");
        if(fileThumbs.TryGetValue(key,out var cached))return cached;
        var file=await StorageFile.GetFileFromPathAsync(key.Path);
        using var stream=await file.OpenAsync(FileAccessMode.Read);
        var decoder=await BitmapDecoder.CreateAsync(stream);
        uint w=decoder.PixelWidth,h=decoder.PixelHeight;
        if(w==0||h==0||(ulong)w*h>64_000_000)throw new IOException("Image dimensions exceed the safe preview limit.");
        double factor=Math.Min(1,Math.Min(800d/w,600d/h));
        stream.Seek(0);
        var bitmap=new BitmapImage{DecodePixelWidth=Math.Max(1,(int)(w*factor)),DecodePixelHeight=Math.Max(1,(int)(h*factor)),AutoPlay=false};
        await bitmap.SetSourceAsync(stream);token.ThrowIfCancellationRequested();
        if(await LocalFileManager.PreviewKeyAsync(entry,token)!=key)throw new IOException("The image changed during preview.");
        while(fileThumbs.Count>=8&&fileThumbOrder.Count>0)fileThumbs.Remove(fileThumbOrder.Dequeue());
        fileThumbs[key]=bitmap;fileThumbOrder.Enqueue(key);
        return bitmap;
    }
}
