using Ouzen.Files;

namespace Ouzen;

internal sealed partial class MainWindow
{
    // Opt-in only on a new hosted Windows profile. Uses the same page and commands
    // as a normal user, never the user's real folders.
    async Task CheckFileManagerAsync()
    {
        if(!CheckLibrary||Environment.GetEnvironmentVariable("OUZEN_CHECK_FILES")!="1")
            throw new InvalidOperationException("File manager QA is restricted to hosted fixtures.");
        var current=AppWindow.Size;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(current.Width+1536-(int)root.ActualWidth,current.Height+864-(int)root.ActualHeight));
        await Task.Delay(1000);
        Go("files");
        var fixture=Directory.CreateTempSubdirectory("Ouzen-file-ui-").FullName;
        try{
            var left=Directory.CreateDirectory(Path.Combine(fixture,"left")).FullName;
            var right=Directory.CreateDirectory(Path.Combine(fixture,"right")).FullName;
            await File.WriteAllTextAsync(Path.Combine(left,"Ouzen sample.txt"),"QA preview");
            Directory.CreateDirectory(Path.Combine(left,"folder"));
            await ReadFilePane(0,left);
            if(vm.Page!="files"||FilePanes[0].Current.Listing?.Entries.Length!=2||FilePanes[0].List?.Items.Count!=2)
                throw new InvalidOperationException("Actual File Manager list unavailable");
            await Capture("Files-single");
            await OrganizerPress(L("Dual pane","جزءان"));
            if(!fileDual)throw new InvalidOperationException("Dual pane did not activate");
            await ReadFilePane(1,right);
            if(FilePanes[1].List==null||FilePanes[1].Current.Listing?.Entries.Length!=0)
                throw new InvalidOperationException("Second real file pane unavailable");
            await Capture("Files-dual");
            NewFileTab(0);
            await ReadFilePane(0,left,"Ouzen");
            if(FilePanes[0].Tabs.Count!=2||FilePanes[0].Current.Listing?.Entries.Single().Name!="Ouzen sample.txt")
                throw new InvalidOperationException("Tab or folder filter failed");
            var row=FilePanes[0].List!.Items.OfType<FileRow>().Single();
            FilePanes[0].List!.SelectedItem=row;
            var transfer=TransferFileSelection(0,false);
            await OrganizerPress(L("Continue","متابعة"),true);
            await transfer;
            if(!File.Exists(Path.Combine(right,row.Name))||File.ReadAllText(Path.Combine(right,row.Name))!="QA preview")
                throw new InvalidOperationException("Native file-manager copy action failed");
            if(!File.Exists(Path.Combine(left,row.Name)))throw new InvalidOperationException("Copy modified the original");
            CloseFileTab(0);
            if(FilePanes[0].Tabs.Count!=1)throw new InvalidOperationException("Tab close failed");
            Program.Log("File manager QA passed "+(Ar?"AR":"EN"));
            await ExitAll();
        }finally{
            CancelFileLoads();
            Directory.Delete(fixture,true);
        }
    }
}
