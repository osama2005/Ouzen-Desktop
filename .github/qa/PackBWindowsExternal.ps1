# Exact uninstrumented product runtime, fresh hosted account only.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][ValidateSet('Theme','Schedule','Shortcuts','Overview')][string]$Part,[ValidateSet('en','ar')][string]$Language='en')
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS-ne'true'-or$env:RUNNER_ENVIRONMENT-ne'github-hosted'-or!$env:RUNNER_TEMP-or![Environment]::UserInteractive){throw 'Disposable hosted interactive runner required'}
$app=[IO.Path]::GetFullPath($App)
$launcher=Join-Path $app 'OuzenDesktop.exe'
$expectedUi=Join-Path $app 'Ouzen.Desktop.UI.exe'
$expectedCore=Join-Path $app 'Ouzen.Desktop.Core.exe'
foreach($file in @($launcher,$expectedUi,$expectedCore)){if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing exact candidate $file"}}
$state=Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
if((Test-Path -LiteralPath $state)-or(Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI,OuzenDesktop,pecofence -ErrorAction SilentlyContinue)){throw 'Refusing non-fresh profile or existing application'}
$fixture=Join-Path $env:RUNNER_TEMP ('Ouzen-PackB-'+[Guid]::NewGuid().ToString('N'))
if(Test-Path -LiteralPath $fixture){throw 'Unexpected existing fixture'}
New-Item -ItemType Directory -Path $fixture,$state|Out-Null
$utf8=[Text.UTF8Encoding]::new($false)
$settings=Join-Path $state 'settings.json'
$db=Join-Path $state 'library.db'
$base=Join-Path $fixture 'manual.png'
$day=Join-Path $fixture 'day.png'
$night=Join-Path $fixture 'night.png'
$override=Join-Path $fixture 'profile.png'
$unique='QA palette '+[Guid]::NewGuid().ToString('N').Substring(0,8)
$wallName=$unique
$themeName=$wallName+$(if($Language-eq'ar'){' ألوان'}else{' colors'})
$profileName='QA custom wallpaper'
$clockId='PackB-clock'
$widget=@{id=$clockId;type='clock';name='PackB independent clock';enabled=$false;x=40;y=40;width=220;height=120;bg='#455667';fg='#EEDDEE';accent='#DAA566';style='solid';night=$true}
$seed=[ordered]@{schema=1;lang=$Language;profile='desktop';appearance='light';accent='#287EFF';theme='Ouzen Blue';workspacePalette='graphite';automatic=$true;tray=$true;confirmExit=$false;hideIcons=$false;organizerStartup=$false;githubUpdates=$false;autoUpdates=$false;startup=$false;minimized=$false;history=$false;widgets=@($widget);docks=@();groups=@();rules=@();walls=@{}}
function L([string]$En,[string]$Ar){if($Language-eq'ar'){$Ar}else{$En}}
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
public static class PackBTestNative {
  delegate bool EnumProc(IntPtr h,IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc fn,IntPtr lp);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int count);
  [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
  public static void CloseOwnedEngine(int pid){
    var found=new List<IntPtr>();
    EnumWindows((h,l)=>{uint p;GetWindowThreadProcessId(h,out p);if(p==(uint)pid){var name=new StringBuilder(128);GetClassName(h,name,name.Capacity);if(name.ToString()=="Ouzen.Desktop.Engine")found.Add(h);}return true;},IntPtr.Zero);
    if(found.Count!=1||!PostMessage(found[0],0x0010,IntPtr.Zero,IntPtr.Zero))throw new InvalidOperationException("Exact owned engine normal close unavailable");
  }
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int n);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [StructLayout(LayoutKind.Sequential)] public struct PowerStatus {
    public byte ACLineStatus,BatteryFlag,BatteryLifePercent,SystemStatusFlag;
    public uint BatteryLifeTime,BatteryFullLifeTime;
  }
  [DllImport("kernel32.dll",SetLastError=true)] public static extern bool GetSystemPowerStatus(out PowerStatus status);
  [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface DesktopWallpaper {
    [PreserveSig] int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id,[MarshalAs(UnmanagedType.LPWStr)] string path);
    [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id,[MarshalAs(UnmanagedType.LPWStr)] out string path);
    [PreserveSig] int GetMonitorDevicePathAt(uint index,[MarshalAs(UnmanagedType.LPWStr)] out string id);
    [PreserveSig] int GetMonitorDevicePathCount(out uint count);
  }
  public static string[] ReadWallpapers(){
    var instance=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
    try{
      var desktop=(DesktopWallpaper)instance;
      uint count;Marshal.ThrowExceptionForHR(desktop.GetMonitorDevicePathCount(out count));
      if(count==0||count>64)throw new InvalidOperationException("Native wallpaper monitors unavailable or out of bounds");
      var result=new string[count];
      for(uint index=0;index<count;index++){
        string id;Marshal.ThrowExceptionForHR(desktop.GetMonitorDevicePathAt(index,out id));
        string path;Marshal.ThrowExceptionForHR(desktop.GetWallpaper(id,out path));
        result[index]=path;
      }
      return result;
    }finally{Marshal.FinalReleaseComObject(instance);}
  }
  public static IntPtr[] Owned(int pid){
    var found=new List<IntPtr>();
    EnumWindows((h,l)=>{uint p;GetWindowThreadProcessId(h,out p);if(p==(uint)pid&&IsWindowVisible(h))found.Add(h);return true;},IntPtr.Zero);
    return found.ToArray();
  }
  public static void FocusOwned(IntPtr h,int pid){
    uint p;GetWindowThreadProcessId(h,out p);if(p!=(uint)pid||!IsWindowVisible(h))throw new InvalidOperationException("Wrong UI owner");
    ShowWindow(h,3);SetForegroundWindow(h);
  }

}
'@
function Wait-Exact([scriptblock]$Check,[string]$Why,[int]$Seconds=20){
 $deadline=[DateTime]::UtcNow.AddSeconds($Seconds)
 do{if(& $Check){return};Start-Sleep -Milliseconds 150}while([DateTime]::UtcNow-lt$deadline)
 throw $Why
}
function Exact-Process([string]$Name,[string]$Path){
 $items=@(Get-Process -Name $Name -ErrorAction SilentlyContinue|Where-Object {!$_.HasExited})
 if(!$items.Count){return $null}
 if($items.Count-ne 1){throw "Unexpected executable: $Name"}
 $actual=$items[0].Path
 if($items[0].HasExited){return $null}
 if(!$actual-or![string]::Equals($actual,$Path,[StringComparison]::OrdinalIgnoreCase)){throw "Unexpected executable: $Name"}
 return $items[0]
}
function Ui { Exact-Process 'Ouzen.Desktop.UI' $expectedUi }
function Core { Exact-Process 'Ouzen.Desktop.Core' $expectedCore }
function Read-Settings {
 if(!(Test-Path -LiteralPath $settings)){throw 'Candidate settings missing'}
 Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json -AsHashtable
}
function Order-Json($value){
 if($value -is [Collections.IDictionary]){
  $result=[ordered]@{}
  foreach($key in @($value.Keys|Sort-Object -CaseSensitive)){$result[$key]=Order-Json $value[$key]}
  return ,$result
 }
 if($value -is [Collections.IEnumerable] -and $value -isnot [string]){
  $result=@();foreach($item in $value){$result+=,(Order-Json $item)}
  return ,$result
 }
 return ,$value
}
function Canon($value){ConvertTo-Json -InputObject (Order-Json $value) -Depth 60 -Compress}
function Assert-SavedUnchanged([string]$before,[string[]]$keys){
 $baseline=$before|ConvertFrom-Json -AsHashtable
 $now=Read-Settings
 foreach($key in $keys){if((Canon $now[$key])-cne(Canon $baseline[$key])){throw "Unexpected write to $key"}}
}
$AE=[System.Windows.Automation.AutomationElement];$Tree=[System.Windows.Automation.TreeScope]
function Owned-Nodes([string]$Value,[switch]$Id){
 $process=Ui
 if(!$process){return}
 $prop=if($Id){$AE::AutomationIdProperty}else{$AE::NameProperty}
 $condition=[System.Windows.Automation.PropertyCondition]::new($prop,$Value)
 $seen=[Collections.Generic.HashSet[string]]::new()
 foreach($h in [PackBTestNative]::Owned($process.Id)){
  try{
   $root=$AE::FromHandle($h)
   foreach($element in $root.FindAll($Tree::Descendants,$condition)){
    if($element.Current.ProcessId-eq$process.Id-and$seen.Add(($element.GetRuntimeId()-join','))){$element}
   }
  }catch [System.Windows.Automation.ElementNotAvailableException]{}
 }
}
function Exact-Control([string]$Value,[switch]$Id,[string]$Pattern='Any',[switch]$NoAncestor,[int]$Seconds=12){
 $deadline=[DateTime]::UtcNow.AddSeconds($Seconds)
 $patternId=switch($Pattern){
  'Invoke'{[System.Windows.Automation.InvokePattern]::Pattern}
  'Toggle'{[System.Windows.Automation.TogglePattern]::Pattern}
  'Expand'{[System.Windows.Automation.ExpandCollapsePattern]::Pattern}
  'Selection'{[System.Windows.Automation.SelectionItemPattern]::Pattern}
 }
 do{
  $candidates=[Collections.Generic.List[object]]::new()
  $seen=[Collections.Generic.HashSet[string]]::new()
  foreach($origin in @(Owned-Nodes $Value -Id:$Id)){
   try{
    $node=$origin
    for($i=0;$node-and$i-lt 5;$i++){
     if($node.Current.ProcessId-ne(Ui).Id){break}
     $p=$null
     if($Pattern-eq'Any'-or$node.TryGetCurrentPattern($patternId,[ref]$p)){
      if($node.Current.IsEnabled-and$seen.Add(($node.GetRuntimeId()-join','))){$candidates.Add(@{Element=$node;Pattern=$p})}
      break
     }
     if($NoAncestor-or$Id){break}
     $node=[System.Windows.Automation.TreeWalker]::RawViewWalker.GetParent($node)
    }
   }catch [System.Windows.Automation.ElementNotAvailableException]{}
  }
  $visible=@($candidates|Where-Object{!$_.Element.Current.IsOffscreen})
  if($visible.Count-eq 1){return $visible[0]}
  if($visible.Count-gt 1){throw "Ambiguous visible owned control: $Value ($($visible.Count))"}
  if($candidates.Count-eq 1){return $candidates[0]}
  if($candidates.Count-gt 1){throw "Ambiguous offscreen owned control: $Value"}
  Start-Sleep -Milliseconds 150
 }while([DateTime]::UtcNow-lt$deadline)
 throw "Exact owned control unavailable: $Value [$Pattern]"
}
function Reveal($node){
 if($node.Current.ProcessId-ne(Ui).Id){throw 'Refusing foreign control'}
 if(!$node.Current.IsOffscreen){return}
 $item=$null
 if($node.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$item)){
  $item.ScrollIntoView();Start-Sleep -Milliseconds 250
 }
 if(!$node.Current.IsOffscreen){return}
 $walker=[System.Windows.Automation.TreeWalker]::RawViewWalker
 $parent=$walker.GetParent($node)
 for($i=0;$parent-and$i-lt 20;$i++){
  if($parent.Current.ProcessId-ne(Ui).Id){break}
  $scroll=$null
  if($parent.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern,[ref]$scroll)-and$scroll.Current.VerticallyScrollable){
   foreach($percent in @(0,20,40,60,80,100)){
    $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll,[double]$percent);Start-Sleep -Milliseconds 180
    if(!$node.Current.IsOffscreen){return}
   }
  }
  $parent=$walker.GetParent($parent)
 }
 if($node.Current.IsOffscreen){throw "Cannot reveal exact owned control: $($node.Current.AutomationId) / $($node.Current.Name)"}
}
function Press([string]$Name,[switch]$Id){
 $c=Exact-Control $Name -Id:$Id -Pattern Invoke
 Reveal $c.Element
 if($c.Element.Current.ProcessId-ne(Ui).Id-or$c.Element.Current.IsOffscreen-or!$c.Element.Current.IsEnabled){throw "Refusing inaccessible $Name"}
 $c.Pattern.Invoke()
 Write-Host "UIA invoke $Name"
 Start-Sleep -Milliseconds 300
}
function Toggle([string]$Name,[bool]$On){
 $control=Exact-Control $Name -Pattern Toggle -NoAncestor
 Reveal $control.Element
 $wanted=if($On){[System.Windows.Automation.ToggleState]::On}else{[System.Windows.Automation.ToggleState]::Off}
 if($control.Pattern.Current.ToggleState-ne$wanted){$control.Pattern.Toggle()}
 Wait-Exact {try{
  $next=Exact-Control $Name -Pattern Toggle -NoAncestor -Seconds 2
  return $next.Pattern.Current.ToggleState-eq$wanted
 }catch{return $false}} "Toggle did not change: $Name" 8
}
function Nav([string]$Page){
 Press ("Ouzen.Nav."+$Page) -Id
 Wait-Exact {try{$node=(Exact-Control ("Ouzen.Nav."+$Page) -Id -Seconds 2).Element;return ![string]::IsNullOrWhiteSpace($node.Current.ItemStatus)}catch{return $false}} "Actual nav page not selected: $Page" 10
}
function Assert-Title([string]$Title,[string]$Primary=''){
 # Read-only title assertion: WinUI exposes both a ContentDialog peer
 # and its title TextBlock with the same Name. Never choose one of them
 # for invocation. Every real action remains an exact unique Invoke peer.
 $script:actualTitle=@()
 Wait-Exact {
  $owned=@(Owned-Nodes $Title|Where-Object {$_.Current.IsEnabled})
  $all=@($owned|Where-Object {!$_.Current.IsOffscreen})
  if(!$all.Count-and$owned.Count-eq 1){
   try{Reveal $owned[0];$all=@($owned|Where-Object {!$_.Current.IsOffscreen})}catch{return $false}
  }
  if(!$all.Count){return $false}
  $script:actualTitle=$all
  return $true
 } "Exact owned visible title unavailable: $Title" 12
 if($Primary){
  $action=(Exact-Control $Primary -Pattern Invoke).Element
  Reveal $action
  if($action.Current.IsOffscreen-or$action.Current.ProcessId-ne(Ui).Id){throw "Expected owned modal primary unavailable: $Primary"}
  # Each accessible title representation must be owned; require at least
  # one exact title in the same non-main-window UI subtree as the primary.
  $walk=[System.Windows.Automation.TreeWalker]::RawViewWalker
  $ancestor=$action
  $main=$AE::FromHandle((Ui).MainWindowHandle).GetRuntimeId()-join','
  $matched=$false
  for($i=0;$ancestor-and$i-lt 16;$i++){
   if($ancestor.Current.ProcessId-ne(Ui).Id){break}
   $known=$ancestor.GetRuntimeId()-join','
   if($known-ceq$main){break}
   foreach($titleNode in $script:actualTitle){
    $other=$titleNode
    for($j=0;$other-and$j-lt 16;$j++){
     if($other.Current.ProcessId-ne(Ui).Id){break}
     if(($other.GetRuntimeId()-join',')-ceq$known){$matched=$true;break}
     $other=$walk.GetParent($other)
    }
    if($matched){break}
   }
   if($matched){break}
   $ancestor=$walk.GetParent($ancestor)
  }
  if(!$matched){throw "Exact modal title and primary control have no owned common subtree: $Title / $Primary"}
 }
 Write-Host "Verified exact visible title $Title ($($script:actualTitle.Count) accessibility representation(s))"
}
function Card-Text([string]$Header,[string]$Expected){
 $node=(Exact-Control $Header).Element
 $walk=[System.Windows.Automation.TreeWalker]::RawViewWalker
 $parent=$walk.GetParent($node)
 $condition=[System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty,[System.Windows.Automation.ControlType]::Text)
 for($i=0;$parent-and$i-lt 3;$i++){
  if($parent.Current.ProcessId-ne(Ui).Id){break}
  foreach($text in $parent.FindAll($Tree::Descendants,$condition)){
   if($text.Current.ProcessId-eq(Ui).Id-and$text.Current.Name.Contains($Expected)){return $text.Current.Name}
  }
  $parent=$walk.GetParent($parent)
 }
 throw "Actual scoped overview card lacks expected text: $Header / $Expected"
}
function Assert-CardText([string]$Header,[string]$Expected){[void](Card-Text $Header $Expected)}
function Select-Chord([string]$Action,[string]$Chord){
 $control=Exact-Control ("Ouzen.AppShortcuts."+$Action) -Id -Pattern Expand
 Reveal $control.Element
 # A popup is invoked only for this exact combo; its real enabled list item
 # must be owned and its selection container must identify the same combo.
 $runtime=$control.Element.GetRuntimeId()-join','
 $control.Pattern.Expand()
 $deadline=[DateTime]::UtcNow.AddSeconds(8)
 do{
  foreach($node in @(Owned-Nodes $Chord)){
   try{
    if($node.Current.ProcessId-ne(Ui).Id-or!$node.Current.IsEnabled){continue}
    $selection=$null
    if(!$node.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$selection)){continue}
    $container=$selection.Current.SelectionContainer
    if(!$container-or($container.GetRuntimeId()-join',')-cne$runtime){continue}
    Reveal $node
    if($node.Current.IsOffscreen){continue}
    $selection.Select()
    Write-Host "UIA selected exact shortcut $Action = $Chord"
    try{$control.Pattern.Collapse()}catch [System.Windows.Automation.ElementNotAvailableException]{}
    return
   }catch [System.Windows.Automation.ElementNotAvailableException]{}
  }
  Start-Sleep -Milliseconds 150
 }while([DateTime]::UtcNow-lt$deadline)
 throw "No owned option attached to exact combo: $Action = $Chord"
}
function Save-Png([string]$File,[System.Drawing.Color]$Color){
 $img=[System.Drawing.Bitmap]::new(96,64)
 $g=[System.Drawing.Graphics]::FromImage($img)
 try{$g.Clear($Color);$brush=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255,200,90,40));try{$g.FillRectangle($brush,4,4,20,20)}finally{$brush.Dispose()};$img.Save($File,[System.Drawing.Imaging.ImageFormat]::Png)}
 finally{$g.Dispose();$img.Dispose()}
}
function Seed-Library {
 # Strictly the fresh test database and synthetic image only. The product
 # opens the normal library and its own image decoder/preview thereafter.
 & python -c 'import sqlite3,sys;db,path,name=sys.argv[1:];c=sqlite3.connect(db);c.execute("CREATE TABLE media(path TEXT COLLATE NOCASE PRIMARY KEY,name TEXT,kind TEXT,res TEXT,cover TEXT,star INTEGER DEFAULT 0,used INTEGER DEFAULT 0,category TEXT DEFAULT \x27\x27)");c.execute("CREATE TABLE saved(kind TEXT,name TEXT,content TEXT,PRIMARY KEY(kind,name))");c.execute("INSERT INTO media(path,name,kind,res,cover) VALUES(?,?,?,?,?)",(path,name,"image","96 x 64",path));c.commit();c.close()' $db $day $wallName
 if($LASTEXITCODE-ne 0){throw 'Synthetic library seed failed'}
}
function Read-Theme {
 & python -c 'import sqlite3,sys;c=sqlite3.connect("file:"+sys.argv[1].replace("\\","/")+"?mode=ro",uri=True);row=c.execute("SELECT content FROM saved WHERE kind=? AND name=?",("themes",sys.argv[2])).fetchone();print(row[0] if row else "")' $db $themeName
 if($LASTEXITCODE-ne 0){throw 'Cannot read actual saved-theme row'}
}
function Phase($s){
 $now=Get-Date;$minute=$now.Hour*60+$now.Minute
 $a=[int]$s.timeAppearance.start;$b=[int]$s.timeAppearance.end
 if($a-lt$b){if($minute-ge$a-and$minute-lt$b){return 'night'}}elseif($minute-ge$a-or$minute-lt$b){return 'night'}
 return 'day'
}
function Wait-Wall([string]$Path,[string]$Label,[int]$Seconds=35){
 Wait-Exact {
  $screens=@([PackBTestNative]::ReadWallpapers())
  $screens.Count-gt 0-and@($screens|Where-Object{![string]::Equals($_,$Path,[StringComparison]::OrdinalIgnoreCase)}).Count-eq 0
 } "Actual native wallpaper did not match $Label" $Seconds
 Write-Host "PASS actual native wallpaper $Label (independent Windows IDesktopWallpaper readback, all monitors)"
}
function Rule-Toggle([bool]$Enabled){
 # WinUI may flatten layout Grids and Rows into their section accessibility
 # parent. Prove the actual toggle is in the same visible physical row as
 # the exact synthetic rule label; never choose a generic first section toggle.
 $label='999   ·   '+(L 'Time range' 'وقت محدد')+'   →   '+$profileName
 $node=(Exact-Control $label).Element
 Reveal $node
 $node=(Exact-Control $label).Element
 $rowBounds=$node.Current.BoundingRectangle
 if($node.Current.IsOffscreen-or$rowBounds.IsEmpty-or$rowBounds.Height-le 0-or$rowBounds.Width-le 0){throw 'Exact synthetic rule row label is not visible'}
 $parent=[System.Windows.Automation.TreeWalker]::RawViewWalker.GetParent($node)
 $hit=$null
 for($i=0;$parent-and$i-lt 8;$i++){
  if($parent.Current.ProcessId-ne(Ui).Id){break}
  $seen=[Collections.Generic.HashSet[string]]::new()
  $all=@(foreach($entry in $parent.FindAll($Tree::Descendants,[System.Windows.Automation.Condition]::TrueCondition)){
   if($entry.Current.ProcessId-ne(Ui).Id-or$entry.Current.IsOffscreen-or!$entry.Current.IsEnabled-or$entry.Current.ClassName-notmatch'(^|[.])ToggleSwitch$'){continue}
   $rect=$entry.Current.BoundingRectangle
   if($rect.IsEmpty-or$rect.Height-le 0-or$rect.Width-le 0){continue}
   $overlap=[Math]::Min($rowBounds.Bottom,$rect.Bottom)-[Math]::Max($rowBounds.Top,$rect.Top)
   $center=[Math]::Abs(($rowBounds.Top+$rowBounds.Bottom-$rect.Top-$rect.Bottom)/2)
   # Physical left/right order works for Arabic and English. Require same
   # vertical row overlap; exclude all other suggestion or master switches.
   $beside=($rect.Left-ge($rowBounds.Right-3))-or($rect.Right-le($rowBounds.Left+3))
   if(!$beside-or$overlap-lt([Math]::Min($rowBounds.Height,$rect.Height)*.5)-or$center-gt([Math]::Max(10,[Math]::Min($rowBounds.Height,$rect.Height)))){continue}
   $pat=$null
   if($entry.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$pat)-and$seen.Add(($entry.GetRuntimeId()-join','))){[pscustomobject]@{Element=$entry;Pattern=$pat}}
  })
  if($all.Count-eq 1){$hit=$all[0];break}
  if($all.Count-gt 1){throw 'Ambiguous owned ToggleSwitch peers geometrically adjacent to exact synthetic rule row'}
  $parent=[System.Windows.Automation.TreeWalker]::RawViewWalker.GetParent($parent)
 }
 if(!$hit){throw 'Exact same-row synthetic rule ToggleSwitch unavailable'}
 if($hit.Element.Current.ProcessId-ne(Ui).Id-or$hit.Element.Current.IsOffscreen){throw 'Exact synthetic rule ToggleSwitch ownership or visibility changed'}
 $wanted=if($Enabled){[System.Windows.Automation.ToggleState]::On}else{[System.Windows.Automation.ToggleState]::Off}
 if($hit.Pattern.Current.ToggleState-ne$wanted){$hit.Pattern.Toggle()}
 Wait-Exact {$rules=@((Read-Settings).rules|Where-Object{$_.profile-ceq$profileName -and $_.priority-eq 999 -and $_.trigger-ceq'time'});$rules.Count-eq 1 -and [bool]$rules[0].enabled-eq$Enabled} 'Actual synthetic rule toggle did not persist' 15
 Write-Host "Verified exact synthetic time rule row TogglePattern persisted enabled=$Enabled"
}
function Set-Safe([bool]$Enabled){
 Nav 'settings';Press (L 'Advanced' 'متقدمة')
 $choice=if($Enabled){L 'Enter safe mode' 'تفعيل الوضع الآمن'}else{L 'Leave safe mode' 'الخروج من الوضع الآمن'}
 Press $choice
 $opposite=if($Enabled){L 'Leave safe mode' 'الخروج من الوضع الآمن'}else{L 'Enter safe mode' 'تفعيل الوضع الآمن'}
 Assert-Title $opposite
}
function Exit-Owned{
 # Established native normal shutdown from actual screenshot fixture.
 # The exact packaged core owns the unique Engine HWND; never force-kill.
 $core=Core
 if(!$core){return}
 $ui=Ui
 Write-Host "Closing exact verified synthetic core PID $($core.Id) and UI PID $($ui.Id)"
 [PackBTestNative]::CloseOwnedEngine($core.Id)
 Wait-Exact {
  if(!$core.HasExited-or($ui-and!$ui.HasExited)){return $false}
  $live=@(Get-Process -Name Ouzen.Desktop.Core,Ouzen.Desktop.UI -ErrorAction SilentlyContinue|Where-Object {!$_.HasExited})
  return $live.Count-eq 0-and!(Test-Path -LiteralPath (Join-Path $state 'running.lock'))
 } 'Owned candidate normal cleanup failed' 35
}
function Palette-Contrast([string]$A,[string]$B){
 function Lum([string]$hex){
  if($hex-notmatch'^#[0-9A-Fa-f]{6}$'){throw 'Invalid saved color'}
  $values=@(1,3,5|ForEach-Object{$x=[Convert]::ToInt32($hex.Substring($_,2),16)/255.0;if($x-le .04045){$x/12.92}else{[Math]::Pow(($x+.055)/1.055,2.4)}})
  .2126*$values[0]+.7152*$values[1]+.0722*$values[2]
 }
 $a=Lum $A;$b=Lum $B
 ([Math]::Max($a,$b)+.05)/([Math]::Min($a,$b)+.05)
}
function Open-Exact {
 Remove-Item Env:\OUZEN_CHECK_UI,Env:\OUZEN_CHECK_FILES,Env:\OUZEN_CHECK_ORGANIZER,Env:\OUZEN_CHECK_CHROME,Env:\OUZEN_CHECK_WORKSPACE,Env:\OUZEN_CHECK_APPEARANCE -ErrorAction SilentlyContinue
 Start-Process -FilePath $launcher -ArgumentList '--full'|Out-Null
 Wait-Exact { $p=Ui; $p-and$null-ne(Core)-and[PackBTestNative]::Owned($p.Id).Length-gt 0 } 'Exact app window or native core unavailable' 35
 $p=Ui; $p.Refresh()
 $window=$p.MainWindowHandle
 if($window-eq[IntPtr]::Zero){$window=[PackBTestNative]::Owned($p.Id)|Select-Object -First 1}
 [PackBTestNative]::FocusOwned($window,$p.Id)
 [void](Exact-Control 'Ouzen.Nav.home' -Id -Pattern Invoke -Seconds 25)
}
$seeded=$false
$primaryError=$null
try{
 Save-Png $base ([System.Drawing.Color]::FromArgb(20,72,150))
 Save-Png $day ([System.Drawing.Color]::FromArgb(240,210,72))
 Save-Png $night ([System.Drawing.Color]::FromArgb(15,56,82))
 Save-Png $override ([System.Drawing.Color]::FromArgb(82,130,45))
 if($Part-in @('Theme','Schedule')){Seed-Library}
 if($Part-eq'Schedule'){
  # Seed both real local library names before app starts, then use actual
  # schedule dialog to enable. Preserve manual baseline in settings.
  & python -c 'import sqlite3,sys;c=sqlite3.connect(sys.argv[1]);c.execute("INSERT INTO media(path,name,kind,res,cover) VALUES(?,?,?,?,?)",(sys.argv[2],"QA night local","image","96 x 64",sys.argv[2]));c.commit();c.close()' $db $night
  if($LASTEXITCODE-ne 0){throw 'Synthetic night library fixture failed'}
  $now=Get-Date;$minute=$now.Hour*60+$now.Minute
  $seed.walls=@{'*'=@{path=$base}}
  $seed.custom=@(@{name=$profileName;base='desktop';wall=$override})
  $seed.rules=@(@{trigger='time';start=(($minute+1439)%1440);end=(($minute+10)%1440);profile=$profileName;priority=999;enabled=$false})
  $seed.timeAppearance=@{enabled=$false;start=(($minute+1439)%1440);end=(($minute+2)%1440);
   day=@{wallpaper=$day;theme=@{name='Minimal White';appearance='light';bg='#FFFFFF';fg='#152031';accent='#215F9F'}};
   night=@{wallpaper=$night;theme=@{name='Pure Black';appearance='dark';bg='#000000';fg='#F4F5F7';accent='#6090DB'}}}
 }
 [IO.File]::WriteAllText($settings,(Canon $seed),$utf8)
 $seeded=$true
 Open-Exact
 $baseline=Canon (Read-Settings)
 switch($Part){
 'Theme'{
  $imageSha=(Get-FileHash -LiteralPath $day -Algorithm SHA256).Hash
  Nav 'themes'
  $create=L 'Create colors from wallpaper' 'إنشاء ألوان من الخلفية'
  $preview=L 'Preview colors' 'معاينة الألوان'
  $previewTitle=L 'Preview generated theme' 'معاينة الثيم المستخرج'
  Press $create;Assert-Title (L 'Create theme from wallpaper' 'إنشاء ثيم من الخلفية') $preview
  Press $preview;Assert-Title $previewTitle (L 'Save named theme' 'حفظ الثيم باسم')
  Press (L 'Cancel' 'إلغاء')
  if((Read-Theme)-or(Get-FileHash -LiteralPath $day -Algorithm SHA256).Hash-cne$imageSha){throw 'Cancelled preview unexpectedly wrote theme or changed image'}
  Assert-SavedUnchanged $baseline @('widgets','walls','theme','appearance','accent')
  Write-Host 'PASS actual local image color preview then Cancel, no data changes'
  Press $create;Press $preview;Assert-Title $previewTitle (L 'Save named theme' 'حفظ الثيم باسم')
  Press (L 'Save named theme' 'حفظ الثيم باسم')
  $script:actualTheme=$null
  Wait-Exact {$row=Read-Theme;if(!$row){return $false};$script:actualTheme=$row|ConvertFrom-Json -AsHashtable;return $true} 'Actual named theme did not persist' 15
  if($actualTheme.name-cne$themeName-or$actualTheme.Contains('file')-or(Palette-Contrast $actualTheme.bg $actualTheme.fg)-lt 4.5-or(Palette-Contrast $actualTheme.bg $actualTheme.accent)-lt 4.5){throw 'Actual stored local palette invalid or unexpectedly embeds image path'}
  Assert-SavedUnchanged $baseline @('widgets','walls','theme','appearance','accent')
  Write-Host 'PASS actual unique named theme saved from fixture picture, accessible contrast and no photo inclusion'
  Press (L 'Apply selected parts' 'تطبيق العناصر المحددة')
  Wait-Exact {(Read-Settings).theme-ceq$themeName} 'Real theme apply did not persist' 15
  $s=Read-Settings
  if($s.accent-cne$actualTheme.accent-or$s.workspaceThemeBackground-cne$actualTheme.bg-or$s.workspaceThemeForeground-cne$actualTheme.fg){throw 'Applied actual theme colors differ from saved named palette'}
  Assert-SavedUnchanged $baseline @('widgets','walls')
  if((Get-FileHash -LiteralPath $day -Algorithm SHA256).Hash-cne$imageSha){throw 'Local source image changed'}
  Write-Host 'PASS actual explicit theme Apply preserves independently configured widget and wallpaper settings'
 }
 'Schedule'{
  Wait-Wall $base 'manual baseline'
  Nav 'profiles'
  Press 'Ouzen.Schedule.Configure' -Id
  Assert-Title (L 'Appearance schedule' 'جدولة المظهر') (L 'Save schedule' 'حفظ الجدول')
  Toggle (L 'Enable this schedule' 'تفعيل هذا الجدول') $true
  Press (L 'Save schedule' 'حفظ الجدول')
  Wait-Exact {(Read-Settings).timeAppearance.enabled} 'Actual schedule UI did not save' 15
  $s=Read-Settings
  if($s.timeAppearance.day.wallpaper-cne$day-or$s.timeAppearance.night.wallpaper-cne$night-or$s.timeAppearance.day.theme.name-cne'Minimal White'-or$s.timeAppearance.night.theme.name-cne'Pure Black'){throw 'Saved actual dialog did not preserve selected day/night entries'}
  Assert-SavedUnchanged $baseline @('walls','widgets','rules','automatic','profile')
  $phase=Phase $s
  $wanted=if($phase-eq'night'){$night}else{$day}
  Wait-Wall $wanted "$phase schedule phase"
  if($phase-ne'night'){throw 'Real night-to-day boundary missed in this run; cannot claim boundary test'}
  Wait-Exact {(Phase (Read-Settings))-eq'day'} 'Real clock did not reach day transition' 175
  Wait-Wall $day 'real minute transition to day' 30
  Assert-SavedUnchanged $baseline @('walls','widgets','rules','automatic','profile')
  Toggle (L 'Enable automatic switching' 'تفعيل التبديل التلقائي') $false
  Wait-Wall $base 'automatic master off restores saved manual image'
  Toggle (L 'Enable automatic switching' 'تفعيل التبديل التلقائي') $true
  Wait-Wall $day 'automatic master re-enabled'
  # The sole synthetic rule is initialized disabled before launching the
  # product. Exercise the normal user toggle and independent Windows state.
  Rule-Toggle $true
  Wait-Wall $override 'actual matching custom-profile precedence'
  Nav 'home'
  Wait-Exact {try{Assert-CardText (L 'Current profile' 'الوضع الحالي') $profileName;return $true}catch{return $false}} 'Actual selected custom profile not rendered' 20
  Nav 'profiles';Rule-Toggle $false
  Wait-Wall $day 'schedule restored after profile constraint removed'
  Set-Safe $true
  Wait-Wall $base 'safe mode pauses scheduled override'
  Set-Safe $false
  Wait-Wall $day 'leave safe mode restores scheduled override'
  # Reopen actual profile page from normal app navigation so native state is
  # fetched by normal periodic refresh; explicit UI disable is a final check.
  Nav 'home';Start-Sleep -Milliseconds 800;Nav 'profiles'
  Press 'Ouzen.Schedule.Configure' -Id
  Toggle (L 'Enable this schedule' 'تفعيل هذا الجدول') $false
  Press (L 'Save schedule' 'حفظ الجدول')
  Wait-Wall $base 'explicit UI schedule disabled, normal wallpaper restored'
  Assert-SavedUnchanged $baseline @('walls','widgets','rules','profile')
  if((Read-Settings).timeAppearance.enabled){throw 'Schedule disabled state not persisted'}
  Write-Host 'PASS actual schedule dialog enable/disable, native clock transition, master/custom/safe precedence and unchanged manual configuration'
 }
 'Shortcuts'{
  Nav 'settings'
  Press (L 'Shortcuts' 'الاختصارات')
  Select-Chord 'settings.general' 'Ctrl+Shift+G'
  Select-Chord 'settings.appearance' 'Ctrl+Shift+G'
  Press (L 'Save keyboard shortcuts' 'حفظ اختصارات لوحة المفاتيح')
  Wait-Exact {
   $label=(L 'This combination is assigned twice: ' 'تم تكرار مجموعة المفاتيح: ')+'Ctrl+Shift+G'
   @(Owned-Nodes $label).Count-gt 0
  } 'Actual duplicate shortcut conflict not displayed' 12
  if((Read-Settings).Contains('appShortcuts')){throw 'Duplicate assignment wrote settings'}
  Write-Host 'PASS actual duplicate chord denied; no settings saved'
  Select-Chord 'settings.general' 'Ctrl+Shift+G'
  # The validation failure redraws and discards the invalid unsaved map.
  Select-Chord 'settings.appearance' (L 'Disabled' 'معطّل')
  Select-Chord 'quick' 'Ctrl+Shift+P'
  Press (L 'Save keyboard shortcuts' 'حفظ اختصارات لوحة المفاتيح')
  Wait-Exact {$s=Read-Settings;$s.appShortcuts.'settings.general'-ceq'Ctrl+Shift+G'-and$s.appShortcuts.quick-ceq'Ctrl+Shift+P'} 'Actual valid shortcuts did not persist' 15
  $quick=(Exact-Control 'Ouzen.Toolbar.QuickSearch' -Id).Element
  if(!$quick.Current.Name.Contains('Ctrl+Shift+P')){throw 'Actual toolbar did not reflect new local shortcut'}
  Assert-SavedUnchanged $baseline @('widgets','walls','rules','profile')
  # The app-window command route is exercised by its own UI control; the
  # fixture never injects global keyboard events or claims physical dispatch.
  Press 'Ouzen.Toolbar.QuickSearch' -Id
  $field=(Exact-Control 'Ouzen.QuickSearch.Query' -Id).Element
  $value=$field.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
  $value.SetValue('language startup');Start-Sleep -Milliseconds 350
  $result=(Exact-Control 'Ouzen.QuickSearch.Result.settings.general' -Id).Element
  $selection=$result.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern);$selection.Select()
  Press (L 'Open selected' 'فتح المحدد')
  Assert-Title (L 'Startup & background' 'بدء التشغيل والخلفية')
  Write-Host 'PASS actual local shortcut map and matching toolbar label; actual settings route navigation; physical configured key dispatch intentionally not injected'
  Nav 'settings';Press (L 'Shortcuts' 'الاختصارات');Press (L 'Restore default shortcuts' 'استعادة الاختصارات الافتراضية')
  Assert-Title (L 'Restore Ouzen''s built-in shortcut assignments?' 'استعادة تعيينات اختصارات أوزن الافتراضية؟') (L 'Continue' 'متابعة')
  Press (L 'Continue' 'متابعة')
  Wait-Exact {(Read-Settings).appShortcuts.quick-ceq'Ctrl+K'-and(Read-Settings).appShortcuts.'settings.general'-ceq''} 'Actual default shortcut restore failed' 15
  Write-Host 'PASS explicit default shortcut restore; system-reserved combinations covered by pure fixtures, no global registration or key injection'
 }
 'Overview'{
  Nav 'monitor'
  Assert-Title (L 'Local system overview' 'نظرة عامة محلية للنظام')
  Assert-Title (L 'Battery & power' 'البطارية والطاقة')
  Assert-Title (L 'Network traffic' 'حركة بيانات الشبكة')
  Assert-Title (L 'Disk space & activity' 'مساحة القرص ونشاطه')
  Start-Sleep -Seconds 3
  # The production pipe intentionally rejects PowerShell peer executables.
  # Verify actual displayed card values against independent native Windows power
  # and direct rendered data shape without reading any user files/network.
  $power=[PackBTestNative+PowerStatus]::new()
  if(![PackBTestNative]::GetSystemPowerStatus([ref]$power)){throw 'Independent Windows power status unavailable'}
  $powerTitle=L 'Battery & power' 'البطارية والطاقة'
  if($power.BatteryFlag-ne 255 -and ($power.BatteryFlag-band 128)){Assert-CardText $powerTitle (L 'No battery detected' 'لم تُرصد بطارية')}
  elseif($power.BatteryLifePercent-eq 255){Assert-CardText $powerTitle '—'}
  elseif($power.BatteryLifePercent-le 100){Assert-CardText $powerTitle ([string]$power.BatteryLifePercent+'%')}
  else{throw 'Impossible independent Windows battery percentage'}
  $netTitle=L 'Network traffic' 'حركة بيانات الشبكة'
  $diskTitle=L 'Disk space & activity' 'مساحة القرص ونشاطه'
  $net=Card-Text $netTitle (L 'Received ' 'الاستلام ')
  $pair=[regex]::Match($net,'(?m)'+[regex]::Escape((L 'Received ' 'الاستلام '))+'(?<rx>[^·]+)·\s*'+[regex]::Escape((L 'Sent ' 'الإرسال '))+'(?<tx>[^\r\n]+)')
  if(!$pair.Success){throw 'Actual overview network totals not readable as paired values'}
  $rx=$pair.Groups['rx'].Value.Trim();$tx=$pair.Groups['tx'].Value.Trim()
  if(($rx-eq'—')-xor($tx-eq'—')){throw 'Actual overview reports only one interface total'}
  foreach($v in @($rx,$tx)){if($v-ne'—'-and$v-notmatch'^[\d.,\s]+ GiB$'){throw 'Invalid rendered network amount'}}
  $disk=Card-Text $diskTitle 'R '
  $diskRows=@($disk-split'\r?\n'|Where-Object {$_-match' GiB$'})
  if(!$diskRows.Count-and!($disk-split'\r?\n'|Where-Object{$_.Trim()-eq'—'})){throw 'No rendered drive readings or explicit unavailable marker'}
  foreach($line in $diskRows){
   $m=[regex]::Match($line,'^(?<root>\S+)\s+(?<free>[0-9.,]+)\s*/\s*(?<size>[0-9.,]+) GiB$')
   if(!$m.Success){throw 'Invalid rendered drive record'}
   $free=[double]::Parse($m.Groups['free'].Value,[Globalization.CultureInfo]::InvariantCulture)
   $size=[double]::Parse($m.Groups['size'].Value,[Globalization.CultureInfo]::InvariantCulture)
   if($free-lt 0-or$size-lt$free){throw 'Invalid rendered drive capacity'}
  }
  $note=L 'Live readings from Windows only. Network totals are for active physical network interfaces (LAN included), not Internet-only data, and are not a billing meter. A dash means unavailable.' 'قراءات حيّة من ويندوز فقط. إجمالي الشبكة للواجهات المادية النشطة (يشمل الشبكة المحلية)، وليس استهلاك الإنترنت وحده ولا مقياس فوترة. الشرطة تعني قراءة غير متوفّرة.'
  Assert-Title $note
  Write-Host "PASS actual overview headings and local-only LAN-inclusive explanation, independently verified native power, paired rendered network amounts and rendered drive capacity consistency"
 }
 }
 Write-Host "PASS exact Pack B external $Part / $Language"
}
catch{ $primaryError=$_;throw }
finally{
 if($seeded-and(Core)){
  try{
   Exit-Owned
  }catch{Write-Host "Owned candidate cleanup failed: $_";if(!$primaryError){throw}}
 }
 # Keep fresh-profile settings and logs for CI evidence. Synthetic files are
 # only removed after successful normal shutdown (no active wallpaper owner).
 if(!(Core)-and(Test-Path -LiteralPath $fixture)){Remove-Item -LiteralPath $fixture -Recurse -Force}
}
