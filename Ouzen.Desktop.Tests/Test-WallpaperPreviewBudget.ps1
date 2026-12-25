param([Parameter(Mandatory)][string]$SourceRoot)
$ErrorActionPreference='Stop'
$src=Get-Content -LiteralPath (Join-Path $SourceRoot 'Ouzen.Desktop.Wallpapers/WallpaperPreviewBudget.cs') -Raw
$harness=@'
public static class WallpaperPreviewBudgetChecks {
 public static int Run(){
  int n=0;void Check(bool ok){if(!ok)throw new Exception("Wallpaper preview check "+(n+1));n++;}
  Check(WallpaperPreviewBudget.RequestWidth(true,83,double.NaN,false)==260);
  Check(WallpaperPreviewBudget.RequestWidth(true,300,135,true)==260);
  Check(WallpaperPreviewBudget.RequestWidth(false,300,double.NaN,false)==300);
  Check(WallpaperPreviewBudget.RequestWidth(false,700,double.NaN,true)==650);
  Check(WallpaperPreviewBudget.RequestWidth(false,83,135,false)==135);
  Check(WallpaperPreviewBudget.RequestWidth(false,0,0,false)==48);
  Check(WallpaperPreviewBudget.RequestWidth(false,double.PositiveInfinity,double.NaN,true)==300);
  return n;
 }
}
'@
Add-Type -TypeDefinition ("using System;"+[Environment]::NewLine+$src+[Environment]::NewLine+$harness)
$n=[Ouzen.WallpaperPreviewBudgetChecks]::Run()
Write-Host "PASS $n wallpaper preview decode budget checks"
