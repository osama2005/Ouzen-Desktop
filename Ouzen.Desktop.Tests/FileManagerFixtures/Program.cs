using Ouzen.Files;

int passes=0;
void Check(bool value,string reason){
    if(!value)throw new InvalidOperationException(reason);
    ++passes;Console.WriteLine("PASS "+reason);
}
async Task Refused(Func<Task> action,string reason){
    try{await action();}catch(IOException){Check(true,reason);return;}
    catch(UnauthorizedAccessException){Check(true,reason);return;}
    catch(ArgumentException){Check(true,reason);return;}
    catch(System.ComponentModel.Win32Exception){Check(true,reason);return;}
    throw new InvalidOperationException("Unexpected success: "+reason);
}
async Task Cancelled(Func<Task> action,string reason){
    try{await action();}catch(OperationCanceledException){Check(true,reason);return;}
    throw new InvalidOperationException("Unexpected success: "+reason);
}
var temp=Directory.CreateTempSubdirectory("Ouzen-file-fixture-").FullName;
try{
    string source=Directory.CreateDirectory(Path.Combine(temp,"source")).FullName;
    string target=Directory.CreateDirectory(Path.Combine(temp,"target")).FullName;
    string file=Path.Combine(source,"Report.txt");
    await File.WriteAllTextAsync(file,"أوزن\nFile data");
    Directory.CreateDirectory(Path.Combine(source,"Photos"));
    await File.WriteAllTextAsync(Path.Combine(source,"تقرير.txt"),"Arabic filename");
    var listing=await LocalFileManager.ListAsync(source,"",default);
    Check(listing.Entries.Length==3&&listing.Entries[0].Directory,"real directory listing and directories-first sort");
    Check((await LocalFileManager.ListAsync(source,"report",default)).Entries.Single().Path==file,"case-insensitive filter");
    Check((await LocalFileManager.ListAsync(source,"تقرير",default)).Entries.Single().Name=="تقرير.txt","Arabic filename filter");
    Check((await LocalFileManager.ListAsync(source,"not-found",default)).Entries.Length==0,"empty filter");
    Check((await LocalFileManager.ListAsync(source,"Report",default)).Entries.Length==1&&
        (await LocalFileManager.ListAsync(source,"",default)).Entries.Length==3,"clearing a previously narrowed filename filter restores all entries");
    string oldPhoto=Path.Combine(source,"archive.jpg"),newPhoto=Path.Combine(source,"fresh.jpg"),audio=Path.Combine(source,"fresh.mp3");
    await File.WriteAllBytesAsync(oldPhoto,new byte[128]);await File.WriteAllBytesAsync(newPhoto,new byte[256]);await File.WriteAllBytesAsync(audio,new byte[256]);
    File.SetLastWriteTimeUtc(oldPhoto,DateTime.UtcNow.AddDays(-60));
    var range=new LocalFileManager.AdvancedFilter(LocalFileManager.ItemType.Images,200,300,DateTime.UtcNow.AddDays(-7));
    Check((await LocalFileManager.ListAsync(source,"fresh",default,range)).Entries.Single().Name=="fresh.jpg","combined name, type, size, date filter");
    Check((await LocalFileManager.ListAsync(source,"archive",default,new(LocalFileManager.ItemType.Images,0,128,null,DateTime.UtcNow.AddDays(-30)))).Entries.Single().Name=="archive.jpg","old date and exact size range");
    Check((await LocalFileManager.ListAsync(source,"",default,new(LocalFileManager.ItemType.Folders))).Entries.Single().Name=="Photos","folders type classification");
    Check((await LocalFileManager.ListAsync(source,"",default,new(LocalFileManager.ItemType.Folders,0,1024))).Entries.Length==0,"unknown folder size excluded");
    Check((await LocalFileManager.ListAsync(source,"fresh",default,new(LocalFileManager.ItemType.Audio))).Entries.Single().Name=="fresh.mp3","audio type classification");
    await Refused(()=>LocalFileManager.ListAsync(source,"",default,new(LocalFileManager.ItemType.All,100,9)),"inverted size range rejected");
    await Refused(()=>LocalFileManager.ListAsync(source,"",default,new(LocalFileManager.ItemType.All,null,null,DateTime.UtcNow,DateTime.UtcNow.AddDays(-1))),"inverted date range rejected");

    var report=listing.Entries.Single(e=>e.Path==file);
    var first=await LocalFileManager.CopyAsync(report,target,default);
    Check(File.Exists(file)&&File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(first.Destination)),"copy preserves original and exact contents");
    await Refused(()=>LocalFileManager.CopyAsync(report,target,default),"existing copy destination refused");
    Check(File.ReadAllText(first.Destination)=="أوزن\nFile data","copy collision preserved destination");
    var move=await LocalFileManager.MoveAsync(report,target,"Renamed.txt",default);
    Check(!File.Exists(file)&&File.Exists(move.Destination)&&move.Undo!=null,"same-volume move and verified undo receipt");
    await LocalFileManager.UndoAsync(move.Undo!,default);
    Check(File.Exists(file)&&!File.Exists(move.Destination),"unchanged file undo restores original path");
    var again=await LocalFileManager.MoveAsync(report,target,"Renamed.txt",default);
    await File.WriteAllTextAsync(again.Destination,"changed");
    await Refused(()=>LocalFileManager.UndoAsync(again.Undo!,default),"undo refuses modified file");
    Check(!File.Exists(file)&&File.ReadAllText(again.Destination)=="changed","changed file remains at destination");
    File.Move(again.Destination,file,false);
    await Refused(()=>LocalFileManager.MoveAsync(report,target,"Renamed.txt",default),"outdated selection refuses changed file");
    report=(await LocalFileManager.ListAsync(source,"Report",default)).Entries.Single();
    var collision=await LocalFileManager.MoveAsync(report,target,"Renamed.txt",default);
    await File.WriteAllTextAsync(file,"new original");
    await Refused(()=>LocalFileManager.UndoAsync(collision.Undo!,default),"undo refuses new original-path occupant");
    Check(File.ReadAllText(file)=="new original"&&File.Exists(collision.Destination),"undo does not overwrite new file");
    if(OperatingSystem.IsWindows()){
        string idSource=Path.Combine(source,"identity.txt");
        await File.WriteAllTextAsync(idSource,"identical bytes");
        var idEntry=(await LocalFileManager.ListAsync(source,"identity",default)).Entries.Single();
        var idMove=await LocalFileManager.MoveAsync(idEntry,target,idEntry.Name,default);
        var old=Path.Combine(target,"original-identity.txt");
        var time=File.GetLastWriteTimeUtc(idMove.Destination);
        File.Move(idMove.Destination,old);
        await File.WriteAllTextAsync(idMove.Destination,"identical bytes");
        File.SetLastWriteTimeUtc(idMove.Destination,time);
        await Refused(()=>LocalFileManager.UndoAsync(idMove.Undo!,default),"undo refuses different Windows file identity with identical bytes");
        Check(File.Exists(old)&&File.Exists(idMove.Destination)&&!File.Exists(idSource),"replacement and original remain intact");
    }
    var photos=listing.Entries.Single(e=>e.Directory);
    await File.WriteAllTextAsync(Path.Combine(photos.Path,"child.txt"),"nested");
    await Refused(()=>LocalFileManager.CopyAsync(photos,photos.Path,default),"copy into source descendant rejected");
    var folderCopy=await LocalFileManager.CopyAsync(photos,target,default);
    Check(File.ReadAllText(Path.Combine(folderCopy.Destination,"child.txt"))=="nested"&&Directory.Exists(photos.Path),"recursive staged folder copy");
    var folderMove=await LocalFileManager.MoveAsync(photos,target,"MovedPhotos",default);
    Check(folderMove.Undo==null&&File.Exists(Path.Combine(folderMove.Destination,"child.txt"))&&!Directory.Exists(photos.Path),"folder move without unsupported undo");
    await Refused(()=>LocalFileManager.NewFolderAsync(target,"../outside",default),"traversal name rejected");
    await Refused(()=>LocalFileManager.NewFolderAsync(target,"CON",default),"reserved Windows device name rejected");
    await Refused(()=>LocalFileManager.NewFolderAsync(target,"x:stream",default),"alternate stream name rejected");
    await Refused(()=>LocalFileManager.NewFolderAsync(target,"MovedPhotos",default),"existing folder creation refused");
    var made=await LocalFileManager.NewFolderAsync(target,"new directory",default);
    Check(Directory.Exists(made),"actual folder creation");
    using var cancelled=new CancellationTokenSource();cancelled.Cancel();
    await Cancelled(()=>LocalFileManager.ListAsync(source,"",cancelled.Token),"pre-cancelled listing");
    await Cancelled(()=>LocalFileManager.CopyAsync(report,made,cancelled.Token),"pre-cancelled copy");
    Check(!Directory.EnumerateFileSystemEntries(made).Any(),"cancelled copy left no destination");
    Check(await LocalFileManager.TextPreviewAsync(file,default)=="new original","UTF8 text preview");
    string binary=Path.Combine(source,"binary.txt");await File.WriteAllBytesAsync(binary,[0,1,2]);
    await Refused(()=>LocalFileManager.TextPreviewAsync(binary,default),"binary-as-text rejected");
    string linked=Path.Combine(source,"linked");
    bool hasLink=false;
    try{Directory.CreateSymbolicLink(linked,target);hasLink=true;}
    catch(UnauthorizedAccessException){Console.WriteLine("SKIP symlink fixture: Windows privilege not available");}
    catch(IOException){Console.WriteLine("SKIP symlink fixture: filesystem capability not available");}
    if(hasLink){
        var link=(await LocalFileManager.ListAsync(source,"linked",default)).Entries.Single();
        Check(link.Link,"link shown without following target");
        await Refused(()=>LocalFileManager.ListAsync(linked,"",default),"linked directory navigation refused");
        await Refused(()=>LocalFileManager.CopyAsync(link,made,default),"linked directory copy refused");
    }
    var batch=Directory.CreateDirectory(Path.Combine(temp,"batch-rename")).FullName;
    string b1=Path.Combine(batch,"old-a.txt"),b2=Path.Combine(batch,"old-ب.jpg");
    await File.WriteAllTextAsync(b1,"first batch data");await File.WriteAllTextAsync(b2,"ثاني ملف");
    var picked=(await LocalFileManager.ListAsync(batch,"old-",default)).Entries;
    var rule=new LocalFileManager.BatchRule("old-","","new-","-test",true,7);
    var planned=await LocalFileManager.PreviewBatchRenameAsync(batch,picked.Reverse().ToArray(),rule,default);
    Check(planned.Items.Count==2&&Path.GetFileName(planned.Items[0].To)=="new-a-test-007.txt"&&
        Path.GetFileName(planned.Items[1].To)=="new-ب-test-008.jpg","batch preview uses deterministic numbering and preserves extensions");
    Check(File.Exists(b1)&&File.Exists(b2)&&planned.Items.All(i=>!File.Exists(i.To)),"batch preview changes no files");
    await Cancelled(()=>LocalFileManager.PreviewBatchRenameAsync(batch,picked,rule,cancelled.Token),"pre-cancelled batch preview is read-only");
    await Refused(()=>LocalFileManager.PreviewBatchRenameAsync(batch,picked,new(Prefix:"../"),default),"batch rule rejects traversal");
    await Refused(()=>LocalFileManager.PreviewBatchRenameAsync(batch,picked,new(Find:"old-a",Replace:"CON"),default),"batch reserved names are rejected");
    string untouched=Path.Combine(batch,"other.txt");await File.WriteAllTextAsync(untouched,"untouched");
    await File.WriteAllTextAsync(planned.Items[1].To,"collision");
    await Refused(()=>LocalFileManager.ApplyBatchRenameAsync(planned,default),"batch apply rejects destination created since preview");
    Check(File.Exists(b1)&&File.Exists(b2)&&File.ReadAllText(planned.Items[1].To)=="collision"&&
        File.ReadAllText(untouched)=="untouched","failed preflight preserves all original and collision contents");
    File.Delete(planned.Items[1].To);
    if(OperatingSystem.IsWindows()){
        // Allow readers to stamp the second file but prevent Windows from
        // renaming it. The first committed rename must be safely rolled back.
        using(var hold=new FileStream(b2,FileMode.Open,FileAccess.Read,FileShare.Read))
            await Refused(()=>LocalFileManager.ApplyBatchRenameAsync(planned,default),"mid-batch native lock triggers rollback");
        Check(File.ReadAllText(b1)=="first batch data"&&File.ReadAllText(b2)=="ثاني ملف"&&
            planned.Items.All(i=>!File.Exists(i.To)),"rollback restored all original paths and byte contents");
    }
    await LocalFileManager.ApplyBatchRenameAsync(planned,default);
    Check(!File.Exists(b1)&&!File.Exists(b2)&&File.ReadAllText(planned.Items[0].To)=="first batch data"&&
        File.ReadAllText(planned.Items[1].To)=="ثاني ملف"&&File.ReadAllText(untouched)=="untouched","batch rename preserved bytes and excluded unselected file");
    await File.WriteAllTextAsync(b1,"new original occupant");
    await Refused(()=>LocalFileManager.UndoBatchRenameAsync(planned,default),"group undo refuses occupied original path");
    Check(File.ReadAllText(b1)=="new original occupant"&&planned.Items.All(i=>File.Exists(i.To)),"group undo preflight never overwrites or partially returns files");
    File.Delete(b1);
    await LocalFileManager.UndoBatchRenameAsync(planned,default);
    Check(File.ReadAllText(b1)=="first batch data"&&File.ReadAllText(b2)=="ثاني ملف"&&planned.Items.All(i=>!File.Exists(i.To)),"group undo restored both exact original names");
    var replan=await LocalFileManager.PreviewBatchRenameAsync(batch,(await LocalFileManager.ListAsync(batch,"old-",default)).Entries,rule,default);
    await LocalFileManager.ApplyBatchRenameAsync(replan,default);
    await File.WriteAllTextAsync(replan.Items[1].To,"changed after apply");
    await Refused(()=>LocalFileManager.UndoBatchRenameAsync(replan,default),"group undo refuses modified destination");
    Check(!File.Exists(b1)&&!File.Exists(b2)&&File.ReadAllText(replan.Items[0].To)=="first batch data"&&
        File.ReadAllText(replan.Items[1].To)=="changed after apply","modified file stays at new name and no partial undo");
    string d1=Path.Combine(batch,"old-x.txt"),d2=Path.Combine(batch,"x-old.txt");
    await File.WriteAllTextAsync(d1,"d1");await File.WriteAllTextAsync(d2,"d2");
    var duplicate=(await LocalFileManager.ListAsync(batch,".txt",default)).Entries.Where(e=>e.Path==d1||e.Path==d2).ToArray();
    await Refused(()=>LocalFileManager.PreviewBatchRenameAsync(batch,duplicate,new(Find:"old",Replace:"",Prefix:"../"),default),"invalid duplicate rule cannot escape folder");
    // A genuine duplicate result: both paths contain different stems, but
    // removing one ASCII marker produces identical destination names.
    string d3=Path.Combine(batch,"xx.txt"),d4=Path.Combine(batch,"x.txt");
    await File.WriteAllTextAsync(d3,"d3");await File.WriteAllTextAsync(d4,"d4");
    var sameResult=(await LocalFileManager.ListAsync(batch,".txt",default)).Entries.Where(e=>e.Path==d3||e.Path==d4).ToArray();
    await Refused(()=>LocalFileManager.PreviewBatchRenameAsync(batch,sameResult,new(Find:"x",Replace:"",Prefix:"common"),default),"duplicate batch destinations rejected");
    Check(File.Exists(d3)&&File.Exists(d4),"duplicate preview keeps all original files");
    var bulk=Directory.CreateDirectory(Path.Combine(temp,"bulk")).FullName;
    for(int i=0;i<LocalFileManager.ResultLimit+2;i++)File.WriteAllText(Path.Combine(bulk,$"name{i:D5}.txt"),"");
    var bounded=await LocalFileManager.ListAsync(bulk,"",default);
    Check(bounded.Limited&&bounded.Entries.Length==LocalFileManager.ResultLimit,"bounded large folder listing");
    Check(ReferenceEquals(LocalFileManager.OrderListing(bounded,0,false),bounded.Entries),"default large-folder order reuses the exact bounded listing");
    var reverse=LocalFileManager.OrderListing(bounded,0,true);
    Check(reverse.Length==bounded.Entries.Length&&reverse.Select(e=>e.Name).SequenceEqual(bounded.Entries.Reverse().Select(e=>e.Name)),"descending bounded listing preserves every exact entry");
    var mixedOrder=LocalFileManager.OrderListing(await LocalFileManager.ListAsync(source,"",default),2,true);
    Check(mixedOrder[0].Directory&&mixedOrder.Skip(1).All(e=>!e.Directory)&&mixedOrder.Skip(1).Select(e=>e.Bytes??0).SequenceEqual(mixedOrder.Skip(1).Select(e=>e.Bytes??0).OrderDescending()),"descending size keeps directories first");
    var indexedEntry=bounded.Entries[0];
    var indexedLabels=new[]{new LocalFileManager.FileLabel(indexedEntry.Path,"red",indexedEntry.Directory,indexedEntry.Bytes,indexedEntry.LastWriteUtc.Ticks-1),
        new LocalFileManager.FileLabel(indexedEntry.Path,"blue",indexedEntry.Directory,indexedEntry.Bytes,indexedEntry.LastWriteUtc.Ticks)};
    var index=LocalFileManager.IndexLabels(indexedLabels);
    Check(LocalFileManager.LabelFor(index,indexedEntry)=="blue"&&LocalFileManager.LabelFor(index,indexedEntry)==LocalFileManager.LabelFor(indexedLabels,indexedEntry),"indexed labels preserve first exact metadata match");
    Check(LocalFileManager.LabelFor(index,indexedEntry with{Link=true}) is null&&LocalFileManager.LabelFor(index,indexedEntry with{LastWriteUtc=indexedEntry.LastWriteUtc.AddSeconds(1)}) is null,"indexed labels refuse linked and stale entries");
    var shown=bounded.Entries.Select(e=>e.Name).ToHashSet(StringComparer.Ordinal);
    var missing=Enumerable.Range(0,LocalFileManager.ResultLimit+2).Select(i=>$"name{i:D5}.txt").First(n=>!shown.Contains(n));
    Check((await LocalFileManager.ListAsync(bulk,missing,default)).Entries.Single().Name==missing,"narrowing filter finds item beyond initial result limit");
    string pins=Path.Combine(temp,"prefs","pins.json");
    LocalFileManager.SavePins(pins,[source,target]);
    Check(LocalFileManager.LoadPins(pins).SequenceEqual(new[]{source,target}),"atomic local pin persistence");
    LocalFileManager.SavePins(pins,[target]);
    Check(LocalFileManager.LoadPins(pins).SequenceEqual(new[]{target}),"pin update");
    await File.WriteAllTextAsync(pins,"not-json");
    Check(LocalFileManager.LoadPins(pins).Length==0,"corrupted pins fail safely");
    // Exact local duplicate review: equal lengths alone are insufficient.
    string dupe=Directory.CreateDirectory(Path.Combine(temp,"duplicates")).FullName;
    string da=Path.Combine(dupe,"first.txt"),db=Path.Combine(dupe,"second.txt"),dc=Path.Combine(dupe,"different.txt");
    await File.WriteAllTextAsync(da,"same payload");await File.WriteAllTextAsync(db,"same payload");await File.WriteAllTextAsync(dc,"diff payload");
    var dupEntries=(await LocalFileManager.ListAsync(dupe,"",default)).Entries;
    var review=await LocalFileManager.FindDuplicatesAsync(dupe,dupEntries,default);
    Check(review.Groups.Length==1&&review.Groups[0].Members.Length==2&&review.Groups[0].Members.All(x=>x.Entry.Path!=dc),"duplicate review hashes contents and excludes equal-length different file");
    var keeper=review.Groups[0].Members[0];var removable=review.Groups[0].Members[1];
    Check(await LocalFileManager.VerifyDuplicateRecycleAsync(keeper,removable,default)==removable.Entry.Path&&File.Exists(keeper.Entry.Path)&&File.Exists(removable.Entry.Path),"duplicate review revalidates both exact files without deleting either");
    await File.WriteAllTextAsync(keeper.Entry.Path,"changed content");
    await Refused(()=>LocalFileManager.VerifyDuplicateRecycleAsync(keeper,removable,default),"changed keeper refuses duplicate recycle");
    Check(File.Exists(keeper.Entry.Path)&&File.Exists(removable.Entry.Path),"duplicate stale protection preserves both files");
    await Cancelled(()=>LocalFileManager.FindDuplicatesAsync(dupe,dupEntries,cancelled.Token),"cancelled duplicate scan is read-only");
    if(OperatingSystem.IsWindows()){
        // NTFS alternate streams are never treated as verified duplicate data.
        // This fixture only creates a synthetic stream in its own test folder.
        var drive=new DriveInfo(Path.GetPathRoot(dupe)!);
        if(drive.DriveFormat.Equals("NTFS",StringComparison.OrdinalIgnoreCase)){
            // Restore equal primary stream, then attach a distinct alternate.
            await File.WriteAllTextAsync(keeper.Entry.Path,"same payload");
            await File.WriteAllTextAsync(keeper.Entry.Path+":ouzen-fixture","extra");
            var adsReview=await LocalFileManager.FindDuplicatesAsync(dupe,(await LocalFileManager.ListAsync(dupe,"",default)).Entries,default);
            Check(adsReview.Groups.Length==0&&adsReview.Skipped>=1,"alternate streams are excluded from duplicate offers");
        }
    }
    string labels=Path.Combine(temp,"prefs","labels.json");
    var tagEntry=(await LocalFileManager.ListAsync(dupe,"different",default)).Entries.Single();
    var tagged=LocalFileManager.ChangeLabel([],tagEntry,"blue");LocalFileManager.SaveLabels(labels,tagged);
    Check(LocalFileManager.LabelFor(LocalFileManager.LoadLabels(labels),tagEntry)=="blue","local color tag persists without modification");
    var cleared=LocalFileManager.ChangeLabel(tagged,tagEntry,null);LocalFileManager.SaveLabels(labels,cleared);
    Check(LocalFileManager.LoadLabels(labels).Length==0&&File.ReadAllText(dc)=="diff payload","clear color label keeps actual file");
    await Refused(()=>Task.Run(()=>LocalFileManager.ChangeLabel(tagged,tagEntry,"invalid")),"reject unrecognized color labels");
    string session=Path.Combine(temp,"prefs","session.json");
    LocalFileManager.SaveSession(session,new(1,true,1,[new([new(source,"report",1,true),new(target,"",0,false)],1),new([new(dupe,"diff",2,false)],0)]));
    var restored=LocalFileManager.LoadSession(session);
    Check(restored is {Dual:true,Active:1}&&restored.Panes[0].Tabs.Length==2&&restored.Panes[0].Index==1&&restored.Panes[1].Tabs[0].Path==dupe&&restored.Panes[1].Tabs[0].Query=="diff","local session remembers pane, tabs, query, selection and order");
    File.WriteAllText(session,"{");Check(LocalFileManager.LoadSession(session)==null,"corrupted local session fails safely");
    var progressEntries=new List<LocalFileManager.TransferProgress>();
    var progressTarget=Directory.CreateDirectory(Path.Combine(temp,"progress")).FullName;
    var progFile=(await LocalFileManager.ListAsync(dupe,"different",default)).Entries.Single();
    var prog=await LocalFileManager.CopyAsync(progFile,progressTarget,default,new InlineProgress<LocalFileManager.TransferProgress>(progressEntries.Add));
    Check(progressEntries.Any(x=>x.Phase=="copy"&&x.Bytes==progFile.Bytes&&x.Files==1)&&progressEntries.Any(x=>x.Phase=="commit")&&File.ReadAllText(prog.Destination)==File.ReadAllText(dc),"copy reports actual bytes before staged no-overwrite commit");
    string cancelData=Path.Combine(dupe,"cancel-transfer.bin");
    await File.WriteAllBytesAsync(cancelData,new byte[4*1024*1024]);
    var cancelEntry=(await LocalFileManager.ListAsync(dupe,"cancel-transfer",default)).Entries.Single();
    using(var activeCancel=new CancellationTokenSource()){
        var signal=new InlineProgress<LocalFileManager.TransferProgress>(x=>{if(x.Phase=="copy"&&x.Bytes>0)activeCancel.Cancel();});
        await Cancelled(()=>LocalFileManager.CopyAsync(cancelEntry,progressTarget,activeCancel.Token,signal),"actual active copy cancellation from byte progress");
    }
    Check(File.Exists(cancelData)&&new FileInfo(cancelData).Length==4*1024*1024&&!File.Exists(Path.Combine(progressTarget,"cancel-transfer.bin")),"active cancellation preserves original and never commits partial destination");
    Check(LocalFileManager.VideoPreviewSupported("fixture.mp4")&&!LocalFileManager.VideoPreviewSupported("fixture.exe"),"local preview video allowlist");
    var k1=await LocalFileManager.PreviewKeyAsync(progFile,default);await File.WriteAllTextAsync(dc,"new contents");
    var current=(await LocalFileManager.ListAsync(dupe,"different",default)).Entries.Single();
    var k2=await LocalFileManager.PreviewKeyAsync(current,default);
    Check(k1!=k2&&k1.Hash!=k2.Hash,"thumbnail cache key incorporates actual content hash, not just path");
    Check(!Directory.EnumerateFileSystemEntries(target).Any(p=>Path.GetFileName(p).StartsWith(".ouzen-copy-")),"successful stages cleaned");
    if(OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("OUZEN_CHECK_RECYCLE")=="1" &&
        Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true"&&Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")=="github-hosted"){
        // Unique disposable file. A separate hosted check verifies the native bin entry.
        string unique="Ouzen-Recycle-QA-"+Guid.NewGuid().ToString("N")+".txt";
        string toRecycle=Path.Combine(temp,unique);
        await File.WriteAllTextAsync(toRecycle,"disposable file");
        await RecycleFile.SendAsync(toRecycle,0);
        Check(!File.Exists(toRecycle),"native Windows Recycle Bin operation completed");
        Console.WriteLine("RECYCLE_FIXTURE="+unique);
    }
    Console.WriteLine("All "+passes+" file-manager fixture checks passed.");
}finally{
    // This fixture is the only owner of this randomly named disposable directory.
    var linkPath=Path.Combine(temp,"source","linked");
    try{if(Directory.Exists(linkPath)&&(File.GetAttributes(linkPath)&FileAttributes.ReparsePoint)!=0)Directory.Delete(linkPath,false);}catch{}
    Directory.Delete(temp,true);
}

sealed class InlineProgress<T>(Action<T> report):IProgress<T>{public void Report(T value)=>report(value);}
