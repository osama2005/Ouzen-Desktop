# Real uninstrumented desktop layout editor UI on a fresh disposable GitHub-hosted Windows account.
# Run pwsh -STA -File DesktopMapWindowsCheck.ps1 ...; workflow verifies whole portable ZIP first.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$App,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedUiSha,
      [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ExpectedCoreSha,
      [Parameter(Mandatory)][string]$Source,
      [Parameter(Mandatory)][string]$Output,
      [ValidateSet('en','ar')][string]$Language='en',[switch]$CheckFence)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or !$env:RUNNER_TEMP -or ![Environment]::UserInteractive){throw 'Fresh interactive GitHub-hosted runner only'}
if([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA'){throw 'Run this UI fixture from STA PowerShell (pwsh -STA)'}
$app=[IO.Path]::GetFullPath($App);$source=[IO.Path]::GetFullPath($Source);$output=[IO.Path]::GetFullPath($Output)
$runnerRoot=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd([char]92,[char]47)+[IO.Path]::DirectorySeparatorChar
if(!$output.StartsWith($runnerRoot,[StringComparison]::OrdinalIgnoreCase)){throw 'Screenshot output must be a separate child of disposable RUNNER_TEMP'}
foreach($p in @(@('Ouzen.Desktop.UI.exe',$ExpectedUiSha),@('Ouzen.Desktop.Core.exe',$ExpectedCoreSha))){
 $f=Join-Path $app $p[0];if(!(Test-Path -LiteralPath $f -PathType Leaf) -or (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ine $p[1]){throw "Exact production identity mismatch $($p[0])"}
}
if(!(Test-Path (Join-Path $app 'OuzenDesktop.exe'))){throw 'Missing production launcher'}
$profile=Join-Path $env:LOCALAPPDATA 'OuzenDesktop';$settings=Join-Path $profile 'settings.json'
if((Test-Path $profile) -or (Get-Process Ouzen.Desktop.Core,Ouzen.Desktop.UI,OuzenDesktop,pecofence -ErrorAction SilentlyContinue)){throw 'Expected fresh disposable profile and no running Ouzen/organizer process'}
if(Test-Path $output){if(@(Get-ChildItem -LiteralPath $output -Force).Count){throw 'Expected empty screenshot output directory'}}
else {New-Item -ItemType Directory -Path $output | Out-Null}
$proj=Join-Path $source 'Ouzen.Desktop.Tests/DesktopMapFixtures/DesktopMapFixtures.csproj'
dotnet run --project $proj -c Release
if($LASTEXITCODE){throw 'Desktop-map pure fixture failed'}
Remove-Item Env:\OUZEN_CHECK_UI,Env:\OUZEN_CHECK_WORKSPACE,Env:\OUZEN_CHECK_FILES,Env:\OUZEN_CHECK_ORGANIZER,Env:\OUZEN_CHECK_CHROME -ErrorAction SilentlyContinue
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase,System.Windows.Forms,System.Drawing
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class MapQaNative {
 delegate bool EnumProc(IntPtr h,IntPtr data);
 [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; public Point(int x,int y){X=x;Y=y;} }
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc call,IntPtr data);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int command);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int count);
 [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
 public static void CloseOwnedEngine(uint pid){
  var matches=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid){var name=new System.Text.StringBuilder(128);GetClassName(h,name,name.Capacity);if(name.ToString()=="Ouzen.Desktop.Engine")matches.Add(h);}return true;},IntPtr.Zero);
  if(matches.Count!=1||!PostMessage(matches[0],0x0010,IntPtr.Zero,IntPtr.Zero))throw new InvalidOperationException("Exact owned engine normal close unavailable");
 }
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [StructLayout(LayoutKind.Sequential)] public struct Rect {public int Left,Top,Right,Bottom;public int Width{get{return Right-Left;}}public int Height{get{return Bottom-Top;}}}
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect rect);
 [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern int GetSystemMetrics(int metric);
 public static Rect Bounds(IntPtr h){Rect r;if(!GetWindowRect(h,out r))throw new InvalidOperationException("Window rectangle unavailable");return r;}
 public static int Dpi(IntPtr h){return (int)GetDpiForWindow(h);}
 public static Rect[] PanelRects(uint pid){
  var result=new List<Rect>();foreach(var h in Owned(pid)){
   var name=new System.Text.StringBuilder(128);GetClassName(h,name,name.Capacity);
   if(name.ToString()=="OuzenPanel")result.Add(Bounds(h));
  }return result.ToArray();
 }
 public static uint Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return p;}
 public static IntPtr[] Owned(uint pid){var list=new List<IntPtr>();EnumWindows((h,d)=>{if(Pid(h)==pid&&IsWindowVisible(h))list.Add(h);return true;},IntPtr.Zero);return list.ToArray();}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
 [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h,uint flag);
 [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,int data,UIntPtr extra);
 public static bool OrganizerWheel(IntPtr child,bool rtl,int delta){
  if(child==IntPtr.Zero||!IsWindowVisible(child))return false;
  var host=GetParent(child);
  if(host==IntPtr.Zero)return false;
  var a=Bounds(child);var b=Bounds(host);
  int l=Math.Max(a.Left,b.Left),r=Math.Min(a.Right,b.Right),t=Math.Max(a.Top,b.Top),bb=Math.Min(a.Bottom,b.Bottom);
  if(r-l<150||bb-t<60)return false;
  int x=l+(int)((r-l)*(rtl?0.30:0.70)),y=t+(bb-t)/2;
  var hit=WindowFromPoint(new Point(x,y));
  if(hit!=child&&!IsChild(child,hit))return false;
  if(!SetCursorPos(x,y))return false;
  mouse_event(0x0800,0,0,delta,UIntPtr.Zero);
  return true;
 }
 public static IntPtr PecoSettingsWindow(uint pid,bool visibleOnly){
  IntPtr result=IntPtr.Zero;int count=0;
  EnumWindows((h,d)=>{
   var cls=new System.Text.StringBuilder(128);GetClassName(h,cls,cls.Capacity);
   if(cls.ToString()=="PecoFence.Settings" || (Pid(h)==pid && cls.ToString()=="OuzenDesktop.Organizer.InlineSettings"))throw new InvalidOperationException("Detached settings window");
   if(cls.ToString()!="WinUIDesktopWin32WindowClass")return true;
   var host=FindWindowEx(h,IntPtr.Zero,"Static","OuzenDesktop.Organizer.InlineHost");
   if(host==IntPtr.Zero||GetParent(host)!=h||Pid(host)!=Pid(h))return true;
   var child=FindWindowEx(host,IntPtr.Zero,"OuzenDesktop.Organizer.InlineSettings",null);
   if(child!=IntPtr.Zero&&GetParent(child)==host&&Pid(child)==pid&&(!visibleOnly||IsWindowVisible(child))){result=child;count++;}
   return true;
  },IntPtr.Zero);
  if(count>1)throw new InvalidOperationException("Duplicate integrated settings");
  return result;
 }
 public static void Focus(IntPtr h){ShowWindow(h,3);SetForegroundWindow(h);}
}
'@
$oldDpi=[MapQaNative]::SetThreadDpiAwarenessContext([IntPtr](-4))
if($oldDpi -eq [IntPtr]::Zero){throw 'Cannot establish screen pixel DPI context'}
function L([string]$en,[string]$ar){if($Language -eq 'ar'){$ar}else{$en}}
function Wait-For([scriptblock]$test,[string]$reason,[int]$seconds=25){
 $end=[DateTime]::UtcNow.AddSeconds($seconds)
 while([DateTime]::UtcNow -lt $end){if(&$test){return};Start-Sleep -Milliseconds 200}
 throw $reason
}
function Exact-Proc([string]$name){
 $p=@(Get-Process -Name $name -ErrorAction SilentlyContinue|Where-Object {!$_.HasExited})
 if(!$p.Count){return $null}
 if($p.Count -ne 1){throw "Unexpected $name process"}
 $actual=$p[0].Path
 if($p[0].HasExited){return $null} # benign shutdown race, never accept a live unknown process
 if(!$actual -or ![string]::Equals($actual,(Join-Path $app "$name.exe"),[StringComparison]::OrdinalIgnoreCase)){throw "Unexpected $name process"}
 return $p[0]
}
function Find-Owned([string]$value,[bool]$id=$false,[string]$control=''){
 $p=Exact-Proc 'Ouzen.Desktop.UI';if(!$p){return}
 $property=if($id){[System.Windows.Automation.AutomationElement]::AutomationIdProperty}else{[System.Windows.Automation.AutomationElement]::NameProperty}
 $condition=[System.Windows.Automation.PropertyCondition]::new($property,$value)
 $found=[Collections.Generic.HashSet[string]]::new()
 foreach($h in [MapQaNative]::Owned([uint32]$p.Id)){
  try{
   $root=[System.Windows.Automation.AutomationElement]::FromHandle($h)
   foreach($e in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)){
    if($e.Current.ProcessId -ne $p.Id -or ($control -and $e.Current.ControlType.ProgrammaticName -ne "ControlType.$control")){continue}
    $key=($e.GetRuntimeId() -join ':')
    if($found.Add($key)){$e}
   }
  }catch{}
 }
}
function Reveal-Owned($element){
 $p=Exact-Proc 'Ouzen.Desktop.UI'
 if(!$p -or $element.Current.ProcessId -ne $p.Id){throw 'Refusing foreign reveal'}
 if(!$element.Current.IsOffscreen){return $true}
 $item=$null
 if($element.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$item)){
  $item.ScrollIntoView();Start-Sleep -Milliseconds 200
 }
 if(!$element.Current.IsOffscreen){return $true}
 $walker=[System.Windows.Automation.TreeWalker]::RawViewWalker
 $parent=$walker.GetParent($element)
 for($i=0;$parent -and $i -lt 15;$i++){
  if($parent.Current.ProcessId-ne$p.Id){break}
  $scroll=$null
  if($parent.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern,[ref]$scroll) -and $scroll.Current.VerticallyScrollable){
   foreach($percent in @(0,20,40,60,80,100)){
    $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll,[double]$percent);Start-Sleep -Milliseconds 150
    if(!$element.Current.IsOffscreen){return $true}
   }
  }
  $parent=$walker.GetParent($parent)
 }
 return !$element.Current.IsOffscreen
}
function Get-One([string]$name,[bool]$id=$false,[string]$type=''){
 $script:qae=$null
 Wait-For {
  $all=@(Find-Owned $name $id $type)
  $hits=@($all | Where-Object {!$_.Current.IsOffscreen})
  if(!$hits.Count -and $all.Count-eq 1 -and (Reveal-Owned $all[0])){$hits=@($all[0])}
  if(!$hits.Count){return $false};if($hits.Count -ne 1){throw "Ambiguous actual control $name ($($hits.Count))"}
  $script:qae=$hits[0];return $true
 } "Actual owned control unavailable: $name"
 return $script:qae
}
function Invoke-Button([string]$name,[bool]$id=$false){
 $script:qap=$null
 Wait-For {
  $hits=@(Find-Owned $name $id 'Button')
  $usable=@(foreach($e in $hits){
   try{
    $pat=$null
    if($e.Current.IsEnabled -and $e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$pat)){
     if(($hits.Count-eq 1 -and (Reveal-Owned $e)) -or !$e.Current.IsOffscreen){[pscustomobject]@{Element=$e;Pattern=$pat}}
    }
   }catch{}
  })
  if(!$usable.Count){return $false};if($usable.Count -ne 1){throw "Ambiguous enabled button $name"}
  $script:qap=$usable[0].Pattern;return $true
 } "No enabled actual owned InvokePattern: $name"
 $script:qap.Invoke();Start-Sleep -Milliseconds 350
}
function Exists([string]$name,[bool]$id=$false,[string]$type=''){return @(Find-Owned $name $id $type).Count -gt 0}
function Exit-Owned {
 $c=Exact-Proc 'Ouzen.Desktop.Core';if(!$c){return}
 $u=Exact-Proc 'Ouzen.Desktop.UI'
 [MapQaNative]::CloseOwnedEngine([uint32]$c.Id)
 if(!$c.WaitForExit(20000)){throw 'Native engine did not close gracefully'}
 if($u -and !$u.WaitForExit(15000)){throw 'Actual UI did not close normally'}
}
function State {Get-Content -LiteralPath $settings -Raw|ConvertFrom-Json -AsHashtable}
function Read-Item([string]$kind,[string]$id){
 $all=@((State)[$kind]|Where-Object {$_.id-ceq$id});if($all.Count-ne1){throw "Ambiguous fixture $id"};return $all[0]
}
function Native-Rects {
 return @([MapQaNative]::PanelRects([uint32](Exact-Proc 'Ouzen.Desktop.Core').Id))
}
function Geometry-Key($r) {return "$($r.Left),$($r.Top),$($r.Width),$($r.Height)"}
function Verify-NativeMove($before,[string]$label) {
 $now=@(Native-Rects)
 if($now.Count-ne$before.Count){throw "Visible native panel count changed $label"}
 $old=@($before|ForEach-Object {Geometry-Key $_}|Sort-Object)
 $new=@($now|ForEach-Object {Geometry-Key $_}|Sort-Object)
 if(($old-join ';')-ceq($new-join ';')){throw "Actual native HWND positions did not change $label"}
}
function Select-MapItem([string]$label) {
 $e=Get-One 'Ouzen.DesktopMap.Item' $true 'ComboBox'
 $pattern=$null
 if(!$e.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$pattern)){throw 'Actual item selector has no expand pattern'}
 $pattern.Expand()
 $row=Get-One $label $false 'ListItem'
 $select=$null
 if(!$row.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$select)){throw 'Actual item selector list has no selection pattern'}
 $select.Select()
 Start-Sleep -Milliseconds 250
 if($pattern.Current.ExpandCollapseState -eq [System.Windows.Automation.ExpandCollapseState]::Expanded){$pattern.Collapse()}
}
function Capture-Actual([string]$label){
 $p=Exact-Proc 'Ouzen.Desktop.UI';$p.Refresh()
 $summary=Get-One 'Ouzen.DesktopMap.Summary' $true
 $walker=[System.Windows.Automation.TreeWalker]::RawViewWalker
 $e=$summary;$rect=$null
 for($i=0;$i-lt 16-and$e;$i++){
  if($e.Current.ProcessId-ne$p.Id){break}
  $r=$e.Current.BoundingRectangle
  if($e.Current.AutomationId-ceq'Ouzen.DesktopMap.Dialog' -and !$r.IsEmpty -and $r.Width-ge300 -and $r.Height-ge250){$rect=$r;break}
  $e=$walker.GetParent($e)
 }
 # Some WinUI dialogs do not surface their ID in UIA. Real full editor pixels
 # are valid evidence only if the visible summary proves the dialog is open.
 if(!$rect){
  $full=[MapQaNative]::Bounds($p.MainWindowHandle)
  $x=$full.Left+16;$y=$full.Top+48;$w=$full.Width-32;$h=$full.Height-64
 }else{
  $x=[int][Math]::Ceiling($rect.Left);$y=[int][Math]::Ceiling($rect.Top)
  $w=[int][Math]::Floor($rect.Right)-$x;$h=[int][Math]::Floor($rect.Bottom)-$y
 }
 if($w-lt300-or$h-lt250){throw 'Actual capture geometry too small'}
 foreach($fx in @(0.1,0.5,0.9)){foreach($fy in @(0.1,0.5,0.9)){
  $point=[MapQaNative+Point]::new(($x+[int]($fx*$w)),($y+[int]($fy*$h)))
  if([MapQaNative]::Pid([MapQaNative]::WindowFromPoint($point))-ne$p.Id){throw 'Screenshot blocker: candidate obscured'}
 }}
 $b=[Drawing.Bitmap]::new($w,$h);$g=[Drawing.Graphics]::FromImage($b)
 try{$g.CopyFromScreen($x,$y,0,0,$b.Size);$path=Join-Path $output "$label-$Language.png";$b.Save($path,[Drawing.Imaging.ImageFormat]::Png)}
 finally{$g.Dispose();$b.Dispose()}
 if((Get-Item $path).Length-lt5000){throw 'Actual capture too small'}
 Write-Host "Captured $label $Language ($w x $h)"
}
# The real WebView provider belongs to a child process. Trust its ancestry,
# not ProcessId equality with the WinUI host; exact native engine identity
# and direct HWND containment have already been checked by PecoSettingsWindow.
function Get-OrganizerControl([IntPtr]$h,[string]$name,[string]$type='', [switch]$Reveal){
 $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$name)
 $script:organizerElement=$null
 $script:organizerScrollAttempts=0
 $script:organizerFoundCount=0
 Wait-For {
  try {
   $root=[System.Windows.Automation.AutomationElement]::FromHandle($h)
   $all=@($root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)|Where-Object {!$type-or$_.Current.ControlType.ProgrammaticName-eq"ControlType.$type"})
   $script:organizerFoundCount=$all.Count
   $matches=@($all|Where-Object {!$_.Current.IsOffscreen})
   if($matches.Count-eq1){$script:organizerElement=$matches[0];return $true}
   if($Reveal-and $matches.Count-eq0-and$script:organizerScrollAttempts-lt12){
    $script:organizerScrollAttempts++
    if($all.Count-eq1){
     $item=$null
     if($all[0].TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$item)){
      $item.ScrollIntoView();Start-Sleep -Milliseconds 250
      if(!$all[0].Current.IsOffscreen){$script:organizerElement=$all[0];return $true}
     }
    }
    # If Chromium exposes only the visible accessibility viewport, scroll
    # physically inside its precise owned child. Never send wheel to Windows
    # Explorer or an unrelated surface; OrganizerWheel checks the hit HWND.
    $delta=if($script:organizerScrollAttempts-le2){480}else{-360}
    if([MapQaNative]::OrganizerWheel($h,($Language-eq'ar'),$delta)){Start-Sleep -Milliseconds 250}
   }
  }catch{}
  return $false
 } "Actual embedded native UIA control absent or ambiguous: $name (visible exact label required)" 45
 return $script:organizerElement
}
function Select-OrganizerPage([IntPtr]$h,[string]$name){
 $link=Get-OrganizerControl $h $name 'Hyperlink'
 $invoke=$null
 if(!$link.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$invoke)){throw 'Original embedded navigation has no invoke pattern'}
 $invoke.Invoke();Start-Sleep -Milliseconds 400
}
function Capture-EmbeddedOrganizer([IntPtr]$h,[uint32]$nativePid){
 $ui=Exact-Proc 'Ouzen.Desktop.UI';$ui.Refresh()
 $main=$ui.MainWindowHandle
 if($main-eq[IntPtr]::Zero-or [MapQaNative]::GetAncestor($h,2)-ne$main-or[MapQaNative]::PecoSettingsWindow($nativePid,$true)-ne$h){throw 'Original controls are not actually contained in the Ouzen main frame'}
 # Ensure at least the original general nav and current panel are rendered.
 $null=Get-OrganizerControl $h (L 'General' 'عام') 'Hyperlink'
 $null=Get-OrganizerControl $h (L 'Show shortcut arrows' 'إظهار أسهم الاختصارات') 'Text' -Reveal
 $full=[MapQaNative]::Bounds($main)
 $x=$full.Left+8;$y=$full.Top+8;$w=$full.Width-16;$height=$full.Height-16
 $virtual=[System.Windows.Forms.SystemInformation]::VirtualScreen
 if($w-lt700-or$height-lt450-or$x-lt$virtual.Left-or$y-lt$virtual.Top-or($x+$w)-gt$virtual.Right-or($y+$height)-gt$virtual.Bottom){throw 'Integrated settings capture outside visible display'}
 foreach($fx in @(0.08,0.5,0.92)){foreach($fy in @(0.08,0.5,0.92)){
  $point=[MapQaNative+Point]::new(($x+[int]($fx*$w)),($y+[int]($fy*$height)))
  $at=[MapQaNative]::WindowFromPoint($point)
  if($at-eq[IntPtr]::Zero-or[MapQaNative]::GetAncestor($at,2)-ne$main){throw 'Integrated capture obscured by unrelated surface'}
 }}
 $b=[Drawing.Bitmap]::new($w,$height);$g=[Drawing.Graphics]::FromImage($b)
 $path=Join-Path $output ("pecofence-settings-"+$Language.ToUpperInvariant()+".png")
 try{$g.CopyFromScreen($x,$y,0,0,$b.Size);$b.Save($path,[Drawing.Imaging.ImageFormat]::Png)}finally{$g.Dispose();$b.Dispose()}
 if((Get-Item $path).Length-lt5000){throw 'Integrated screenshot too small'}
 Write-Host "Captured actual original embedded settings $Language ($w x $height)"
}
function Open-Map([string]$id='Ouzen.DesktopMap.Open') {
 Invoke-Button $id $true
 Get-One 'Ouzen.DesktopMap.Summary' $true|Out-Null
}
function Cancel-Map {
 Invoke-Button (L 'Cancel' 'إلغاء')
 Wait-For {!(Exists 'Ouzen.DesktopMap.Summary' $true)} 'Layout preview did not close'
}
function Apply-Map {
 Invoke-Button (L 'Apply layout' 'تطبيق التخطيط')
 Wait-For {!(Exists 'Ouzen.DesktopMap.Summary' $true)} 'Layout preview did not close after apply'
}
function Undo-Map {
 Invoke-Button 'Ouzen.DesktopMap.Undo' $true
 Invoke-Button (L 'Continue' 'متابعة')
 Start-Sleep -Milliseconds 650
}
function Peco([string[]]$arguments) {
 $exe=Join-Path $app 'OrganizerEngine\pecofence-cli.exe'
 $actual=@(Get-Process pecofence -ErrorAction SilentlyContinue)
 if($actual.Count-ne1-or$actual[0].Path-ine(Join-Path $app 'OrganizerEngine\pecofence.exe')){throw 'Expected only exact embedded organizer process'}
 $statusRaw=& $exe --ascii --compact --timeout 12000 status
 if($LASTEXITCODE){throw 'Embedded organizer status failed'}
 $st=$statusRaw|ConvertFrom-Json
 if($st.pid-ne$actual[0].Id-or$st.configPath-ine(Join-Path $profile 'OrganizerEngine\config.json')){throw 'Unexpected organizer identity/configuration'}
 $raw=& $exe --ascii --compact --timeout 12000 @arguments
 if($LASTEXITCODE){throw "Organizer fixture command failed: $($arguments[0]) $($arguments[1])"}
 return ($raw-join "`n"|ConvertFrom-Json)
}
function Fence-Live([string]$title){
 $rows=@(Peco @('fence','list'))
 $f=@($rows|Where-Object title -eq $title)
 if($f.Count-ne1){throw 'Synthetic fence missing or ambiguous'}
 return $f[0]
}
$primaryError=$null
try{
 New-Item -ItemType Directory -Path $profile|Out-Null
 $fixtureGroup=@{id='map-group';type='group';name='Map Group';enabled=$true;x=50;y=244;width=205;height=120;items=@();locked=$false}
 $fixtureClock=@{id='map-clock';type='clock';name='Map Clock';enabled=$true;x=340;y=120;width=200;height=110;face='studio';autoGrid=$false}
 $fixtureLocked=@{id='map-locked';type='notes';name='Map Fixed';enabled=$true;x=40;y=40;width=190;height=110;locked=$true;face='studio';text="Synthetic only"}
 $fixtureDock=@{id='map-dock';type='dock';desktopOnly=$false;name='Map Dock';enabled=$true;side='bottom';edge=18;icon=32;spacing=12;items=@((Join-Path $env:WINDIR 'explorer.exe'));replaceBar=$false;autohide=$false}
 $seed=@{schema=1;lang=$Language;profile='desktop';tray=$true;confirmExit=$false;hideIcons=$false;organizerStartup=$false;
  githubUpdates=$false;autoUpdates=$false;startup=$false;automatic=$false;walls=@{};rules=@();widgets=@($fixtureClock,$fixtureLocked);docks=@($fixtureDock);groups=@($fixtureGroup)}
 [IO.File]::WriteAllText($settings,($seed|ConvertTo-Json -Depth 20),[Text.UTF8Encoding]::new($false))
 Start-Process -FilePath (Join-Path $app 'OuzenDesktop.exe') -ArgumentList '--full','groups'|Out-Null
 Wait-For {(Exact-Proc 'Ouzen.Desktop.UI')-and(Test-Path (Join-Path $profile 'ui.log'))-and(Select-String -LiteralPath (Join-Path $profile 'ui.log') -SimpleMatch 'Library ready,' -Quiet)} 'Actual UI failed to start' 75
 $p=Exact-Proc 'Ouzen.Desktop.UI';$p.Refresh();[MapQaNative]::Focus($p.MainWindowHandle);Start-Sleep -Milliseconds 1000
 Invoke-Button 'Ouzen.Nav.groups' $true
 Get-One 'Ouzen.DesktopMap.Open' $true 'Button'|Out-Null
 Wait-For {@(Native-Rects).Count-eq4} 'Native synthetic card count mismatch'
 $original=@(Native-Rects)
 $originalHash=(Get-FileHash -LiteralPath $settings).Hash
 Open-Map
 Select-MapItem (L 'Widget · Map Clock' 'ويدجت · Map Clock')
 Invoke-Button 'Ouzen.DesktopMap.Right' $true
 if((Get-FileHash -LiteralPath $settings).Hash-ne$originalHash){throw 'Preview wrote settings'}
 Capture-Actual 'desktop-map-manual'
 Cancel-Map
 if((Get-FileHash -LiteralPath $settings).Hash-ne$originalHash){throw 'Cancel wrote settings'}
 if((@((Native-Rects)|ForEach-Object {Geometry-Key $_}|Sort-Object)-join ';')-ne(@($original|ForEach-Object {Geometry-Key $_}|Sort-Object)-join ';')){throw 'Cancel moved actual native windows'}
 Write-Host 'PASS actual manual preview and cancel; original file and native geometry unchanged'
 Open-Map;Select-MapItem (L 'Widget · Map Clock' 'ويدجت · Map Clock');Invoke-Button 'Ouzen.DesktopMap.Right' $true
 Apply-Map
 Wait-For {(Read-Item 'widgets' 'map-clock').x-eq364} 'Actual widget nudge not persisted'
 Verify-NativeMove $original 'manual widget apply'
 $result=Get-One 'Ouzen.DesktopMap.LastResult' $true 'Text'
 if($result.Current.Name-notmatch (L '^Last action: .*Undo is available' '^آخر إجراء: .*التراجع متاح')){throw 'Actual map save result is missing'}
 if((Read-Item 'widgets' 'map-locked').x-ne40-or(Read-Item 'widgets' 'map-locked').text-ne'Synthetic only'){throw 'Locked fixture changed'}
 Undo-Map
 Wait-For {(Read-Item 'widgets' 'map-clock').x-eq340} 'Guarded native undo did not restore prior widget placement'
 if((@((Native-Rects)|ForEach-Object {Geometry-Key $_}|Sort-Object)-join ';')-ne(@($original|ForEach-Object {Geometry-Key $_}|Sort-Object)-join ';')){throw 'Undo did not restore exact original native geometry'}
 $result=Get-One 'Ouzen.DesktopMap.LastResult' $true 'Text'
 if($result.Current.Name-cne (L 'Last action: Last layout restored.' 'آخر إجراء: أُعيد آخر ترتيب.')){throw 'Actual map restored result is missing'}
 Write-Host 'PASS actual UI widget placement and guarded undo; physical rectangle restored; visible last action confirms save and restore'
 Open-Map;Select-MapItem (L 'Panel · Map Group' 'مجموعة · Map Group');Invoke-Button 'Ouzen.DesktopMap.Right' $true;Apply-Map
 Wait-For {(Read-Item 'groups' 'map-group').x-eq74} 'Actual group placement not saved'
 Undo-Map;Wait-For {(Read-Item 'groups' 'map-group').x-eq50} 'Actual group undo not restored'
 Open-Map;Select-MapItem (L 'Dock · Map Dock' 'الشريط · Map Dock');Invoke-Button 'Ouzen.DesktopMap.Up' $true;Apply-Map
 Wait-For {(Read-Item 'docks' 'map-dock').side-eq'top'} 'Floating dock snap not persisted'
 Undo-Map;Wait-For {(Read-Item 'docks' 'map-dock').side-eq'bottom'} 'Floating dock undo not restored'
 Write-Host 'PASS actual UI legacy panel and floating dock placement plus guarded undo'
 foreach($mode in @('study','work','gaming','minimal')){
  $hash=(Get-FileHash -LiteralPath $settings).Hash
  Open-Map "Ouzen.DesktopMap.Template.$mode"
  if($mode-eq'study'){Capture-Actual 'desktop-map-template'}
  Cancel-Map
  if((Get-FileHash -LiteralPath $settings).Hash-ne$hash){throw "Preview of template $mode wrote settings"}
 }
 $before=@(Native-Rects)
 Open-Map 'Ouzen.DesktopMap.Template.work';Apply-Map
 Verify-NativeMove $before 'work template'
 if((Read-Item 'widgets' 'map-locked').x-ne40-or(Read-Item 'widgets' 'map-locked').text-ne'Synthetic only'-or
    (Read-Item 'docks' 'map-dock').items[0]-ine$fixtureDock.items[0]){throw 'Template changed locked widget or dock content'}
 Undo-Map
 Wait-For {(Read-Item 'widgets' 'map-clock').x-eq340-and(Read-Item 'groups' 'map-group').x-eq50-and(Read-Item 'docks' 'map-dock').side-eq'bottom'} 'Template undo incomplete'
 Write-Host 'PASS all four actual template previews cancel without writes; Work template applies physical placement, preserves contents and can undo'
 if($CheckFence){
  Invoke-Button (L 'Enable organizer' 'تفعيل المنظّم')
  Invoke-Button (L 'Continue' 'متابعة')
  Wait-For {Get-Process pecofence -ErrorAction SilentlyContinue} 'Embedded organizer did not start' 40
  Wait-For {@(Find-Owned 'Ouzen.Organizer.InlineHost' $true|Where-Object {$_.Current.IsEnabled}).Count-ge1} 'Organizer controls not ready' 60
  $pe=@(Get-Process pecofence -ErrorAction SilentlyContinue)
  if($pe.Count-ne1-or$pe[0].Path-ine(Join-Path $app 'OrganizerEngine\pecofence.exe')){throw 'Expected exact bundled PecoFence process'}
  $nativePid=[uint32]$pe[0].Id
  $nativeLog=Join-Path $env:LOCALAPPDATA 'OuzenOrganizer\pecofence.log'
  Wait-For {
   [MapQaNative]::PecoSettingsWindow($nativePid,$true)-ne[IntPtr]::Zero-and
    (Test-Path -LiteralPath $nativeLog)-and
    @(Select-String -LiteralPath $nativeLog -SimpleMatch 'settings: page drawn' -ErrorAction SilentlyContinue).Count-gt0
  } 'Native PecoFence settings did not open and draw on activation' 60
  Write-Host 'PASS original native settings are directly embedded under the actual Ouzen main window'
  $native=[MapQaNative]::PecoSettingsWindow($nativePid,$true)
  Select-OrganizerPage $native (L 'Sorting rules' 'قواعد الفرز')
  $null=Get-OrganizerControl $native (L 'Scheduled organization preview' 'معاينة تنظيم مجدولة') 'Text' -Reveal
  Select-OrganizerPage $native (L 'Fences' 'اللوحات')
  $null=Get-OrganizerControl $native (L 'New smart fence…' 'لوحة ذكية جديدة…') 'Button' -Reveal
  Select-OrganizerPage $native (L 'General' 'عام')
  Capture-EmbeddedOrganizer $native $nativePid

  $title='Ouzen-Map-Fence-'+[Guid]::NewGuid().ToString('N')
  $null=Peco @('fence','create','--title',$title)
  $f=Fence-Live $title
  $null=Peco @('fence','set',$f.id,'autoHeight','false')
  $null=Peco @('fence','set',$f.id,'locked','false')
  $null=Peco @('fence','move',$f.id,'--rect','610,220,180,140')
  $f=Fence-Live $title
  if($f.windowRect.x-ne610-or$f.windowRect.y-ne220-or$f.windowRect.w-ne180-or$f.windowRect.h-ne140){throw 'Synthetic fence geometry did not seed at safe location'}
  Invoke-Button (L 'Refresh status' 'تحديث الحالة')
  Open-Map;Select-MapItem ((L 'Fence · ' 'لوحة PecoFence · ')+$title)
  Invoke-Button 'Ouzen.DesktopMap.Down' $true;Apply-Map
  Wait-For {(Fence-Live $title).windowRect.y-gt220} 'Actual PecoFence movement not reflected in own live geometry'
  Undo-Map
  Wait-For {(Fence-Live $title).windowRect.y-eq220} 'PecoFence guarded undo did not restore original geometry'
  Write-Host 'PASS single embedded real fence movement through map and independent undo'
 }
 Write-Host "PASS Desktop Map fixture ($Language). Multi-monitor mixed-DPI topology covered by pure fixtures; actual hosted display arrangement not changed. Keyboard alternative exercised; physical pointer drag not synthesized."
}catch{$primaryError=$_;throw}finally{
 try{if(Exact-Proc 'Ouzen.Desktop.Core'){Exit-Owned}}catch{Write-Warning "Candidate cleanup blocker: $($_.Exception.Message)";if(!$primaryError){throw}}
 [void][MapQaNative]::SetThreadDpiAwarenessContext($oldDpi)
}
