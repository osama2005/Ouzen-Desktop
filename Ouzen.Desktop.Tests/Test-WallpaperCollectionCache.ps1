param([Parameter(Mandatory)][string]$SourceRoot)
$ErrorActionPreference='Stop'
$src=Get-Content -LiteralPath (Join-Path $SourceRoot 'Ouzen.Desktop.Storage/FavoriteWallpaperLogic.cs') -Raw
$cache=Get-Content -LiteralPath (Join-Path $SourceRoot 'Ouzen.Desktop.Storage/ThumbnailCachePolicy.cs') -Raw
$src=$src -replace '^using System.Text.Json.Nodes;\s*',''
$cache=$cache -replace '^namespace Ouzen;\s*',''
$harness=@'
public static class WallpaperChecks {
 public static int Run(){
  int n=0;void Check(bool ok){if(!ok)throw new Exception("Check "+(n+1));n++;}
  Check(FavoriteWallpaperLogic.ValidName("أوزن")&&!FavoriteWallpaperLogic.ValidName(new string('x',81)));
  var snapshot=FavoriteWallpaperLogic.Snapshot(new[]{"one","ONE","two"});
  Check(FavoriteWallpaperLogic.Read(snapshot).SequenceEqual(new[]{"one","two"}));
  Check(FavoriteWallpaperLogic.Matched(new[]{"one","two"},new[]{"ONE","three"}).SequenceEqual(new[]{"one"}));
  Check(FavoriteWallpaperLogic.Read(new JsonObject()).Length==0);
  Check(FavoriteWallpaperLogic.Read(new JsonObject{["schema"]=1,["paths"]=new JsonArray(JsonValue.Create(7))}).Length==0);
  try{FavoriteWallpaperLogic.Snapshot(Enumerable.Range(0,257).Select(i=>i.ToString()));Check(false);}catch(InvalidDataException){Check(true);}
  Check(ThumbnailCachePolicy.GeneratedName(Guid.NewGuid().ToString("N")+".jpg")&&!ThumbnailCachePolicy.GeneratedName("personal.jpg"));
  string dir=Path.Combine(Path.GetTempPath(),"ouzencachetest-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  try{
   var paths=Enumerable.Range(0,260).Select(i=>Path.Combine(dir,Guid.NewGuid().ToString("N")+".jpg")).ToArray();
   for(int i=0;i<paths.Length;i++){File.WriteAllBytes(paths[i],new byte[1]);File.SetLastWriteTimeUtc(paths[i],DateTime.UtcNow.AddMinutes(i-260));}
   var personal=Path.Combine(dir,"personal.jpg");File.WriteAllText(personal,"not ours");
   var evictions=ThumbnailCachePolicy.Evictions(new DirectoryInfo(dir).EnumerateFiles()).Select(f=>f.FullName).ToArray();
   Check(evictions.SequenceEqual(paths.Take(4)));
   Check(!evictions.Contains(personal)&&File.Exists(personal));
   using(var f=new FileStream(paths[259],FileMode.Open))f.SetLength(ThumbnailCachePolicy.MaxItemBytes+1);
   Check(ThumbnailCachePolicy.Evictions(new DirectoryInfo(dir).EnumerateFiles()).Any(f=>f.FullName==paths[259]));
  }finally{Directory.Delete(dir,true);}
  return n;
 }
}
'@
$imports="using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Text.Json.Nodes;"
Add-Type -TypeDefinition ($imports+[Environment]::NewLine+$src+[Environment]::NewLine+$cache+[Environment]::NewLine+$harness) -CompilerOptions '/nullable:enable'
$n=[Ouzen.WallpaperChecks]::Run()
Write-Host "PASS $n favorite collection/cache checks"
