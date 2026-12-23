# Acceptance probe for the exact candidate, only on an ephemeral hosted Windows runner.
# Call after Ouzen UI has rendered and you know its own MainWindow HWND.
param(
  [Parameter(Mandatory)][Int64]$UiHwnd,
  [Parameter(Mandatory)][bool]$Arabic,
  [Parameter(Mandatory)][string]$ExpectedUiExe,
  [switch]$CheckActualDrag
)
$ErrorActionPreference='Stop'
if ($env:RUNNER_ENVIRONMENT -cne 'github-hosted') { throw 'Native chrome probe requires disposable GitHub hosted Windows' }
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
if(-not ('OuzenChromeProbe' -as [type])){
 Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class OuzenChromeProbe {
 [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
 [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; }
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd,out Rect r);
 [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hwnd,out Rect r);
 [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hwnd,ref Point p);
 [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point p);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
 [DllImport("user32.dll", SetLastError=true)] static extern IntPtr SendMessageTimeout(IntPtr h,uint m,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hwnd);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 public static Int64 Hit(IntPtr h,int x,int y) {
   long packed = (long)((ushort)x) | ((long)((ushort)y)<<16);
   IntPtr result;
   if (SendMessageTimeout(h,0x84,IntPtr.Zero,new IntPtr(packed),2,3000,out result)==IntPtr.Zero) throw new Exception("WM_NCHITTEST timed out");
   return result.ToInt64();
 }
 public static void SysCommand(IntPtr h,int w) {
   IntPtr result;
   if(SendMessageTimeout(h,0x112,new IntPtr(w),IntPtr.Zero,2,3000,out result)==IntPtr.Zero)throw new Exception("WM_SYSCOMMAND failed");
 }
}
'@
}
$h=[IntPtr]$UiHwnd
[uint32]$owner=0
$null=[OuzenChromeProbe]::GetWindowThreadProcessId($h,[ref]$owner)
$p=Get-Process -Id $owner -ErrorAction Stop
if($p.ProcessName -notmatch '^Ouzen\.Desktop\.UI$' -or !$p.Path -or [IO.Path]::GetFullPath($p.Path) -ine [IO.Path]::GetFullPath($ExpectedUiExe)){throw "Refuse to probe non-candidate process: $($p.ProcessName)"}
if([OuzenChromeProbe]::IsZoomed($h) -or [OuzenChromeProbe]::IsIconic($h)){[OuzenChromeProbe]::SysCommand($h,0xF120);Start-Sleep -Milliseconds 350}
$r=New-Object OuzenChromeProbe+Rect
$c=New-Object OuzenChromeProbe+Point
if(-not [OuzenChromeProbe]::GetWindowRect($h,[ref]$r) -or -not [OuzenChromeProbe]::ClientToScreen($h,[ref]$c)){throw 'Native bounds unavailable'}
$x=[int](($r.Left+$r.Right)/2)
$captionDepth=$c.Y-$r.Top
# Native non-client title depth should cover at least 15 DIP and contain real HTCAPTION.
$dpi=[OuzenChromeProbe]::GetDpiForWindow($h)
if($dpi -lt 96){throw "Unexpected candidate DPI: $dpi"}
if($captionDepth -lt (15*$dpi/96)){throw "No separate native caption band: $captionDepth"}
$ys=@([int]($r.Top+$captionDepth*.44),[int]($r.Top+$captionDepth*.63),[int]($r.Top+$captionDepth*.82))
$target=$null
foreach($y in $ys){
 if([OuzenChromeProbe]::Hit($h,$x,$y) -eq 2){$target=$y;break}
}
if($null -eq $target){throw 'Central non-client caption is not draggable'}
Write-Host "Native HTCAPTION verified at $x,$target depth=$captionDepth DPI=$dpi"
$u=[System.Windows.Automation.AutomationElement]::FromHandle($h)
function Element([string]$id){
  $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$id)
  $e=$u.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$condition)
  if($null -eq $e){throw "Actual rendered control missing: $id"}
  return $e
}
$nav=Element 'Ouzen.Nav.home'
$toggle=Element 'Ouzen.Nav.Toggle'
$search=Element 'Ouzen.Toolbar.Search'
$nr=$nav.Current.BoundingRectangle
$tr=$toggle.Current.BoundingRectangle
$sr=$search.Current.BoundingRectangle
if($nr.IsEmpty -or $tr.IsEmpty -or $sr.IsEmpty){throw 'Empty rendered geometry'}
$xnav=$nr.Left+$nr.Width/2
$xtoggle=$tr.Left+$tr.Width/2
$searchX=$sr.Left+$sr.Width/2
if($Arabic){
 if($xnav -le $searchX -or $xtoggle -le $searchX){throw "Arabic nav not physically RIGHT: nav=$xnav toggle=$xtoggle search=$searchX"}
}else{
 if($xnav -ge $searchX -or $xtoggle -ge $searchX){throw "English nav not physically LEFT: nav=$xnav toggle=$xtoggle search=$searchX"}
}
if($sr.Top -lt $c.Y){throw "Search overlaps native title band: search top=$($sr.Top), client top=$($c.Y)"}
Write-Host "Rendered nav correct RTL=$Arabic, top chrome separated"
# All twelve production destinations remain reachable; settings/about are
# pinned and must be visible regardless of scroll position.
$entries=@('home','dock','groups','themes','personal','walls','widgets','files','profiles','monitor','settings','about')
foreach($route in $entries){$null=Element ('Ouzen.Nav.'+$route)}
$sentry=Element 'Ouzen.Nav.settings'
$aentry=Element 'Ouzen.Nav.about'
$srect=$sentry.Current.BoundingRectangle
$arect=$aentry.Current.BoundingRectangle
if($sentry.Current.IsOffscreen -or $aentry.Current.IsOffscreen -or $srect.IsEmpty -or $arect.IsEmpty){throw 'Settings/About must remain actually visible in pinned footer'}
if($srect.Top -ge $arect.Top -or $srect.Top -le $tr.Bottom){throw 'Pinned footer ordering invalid'}
foreach($node in @($sentry,$aentry)){
 $rect=$node.Current.BoundingRectangle
 $center=$rect.Left+$rect.Width/2
 if(($Arabic -and $center -le $searchX) -or (!$Arabic -and $center -ge $searchX)){throw 'Footer lies on wrong physical side'}
}
$dock=Element 'Ouzen.Nav.dock';$groups=Element 'Ouzen.Nav.groups'
$themes=Element 'Ouzen.Nav.themes';$personal=Element 'Ouzen.Nav.personal'
$front=@($nav,$dock,$groups,$themes,$personal)
for($i=1;$i -lt $front.Count;$i++){
 if($front[$i].Current.BoundingRectangle.Top -le $front[$i-1].Current.BoundingRectangle.Top){throw 'Reference primary rail route order invalid'}
}
# Actual visible control names must reflect the fixture language.
if($Arabic -and ($sentry.Current.Name -cne 'الإعدادات' -or $aentry.Current.Name -cne 'حول البرنامج')){throw 'Pinned Arabic route names did not render'}
if(!$Arabic -and ($sentry.Current.Name -cne 'Settings' -or $aentry.Current.Name -cne 'About')){throw 'Pinned English route names did not render'}
Write-Host "PASS all 12 routes and physically pinned Settings/About ($Arabic)"

# A true native maximize/minimize/restore cycle, never fabricated application commands.
try {
 [OuzenChromeProbe]::SysCommand($h,0xF030); Start-Sleep -Milliseconds 350
 if(-not [OuzenChromeProbe]::IsZoomed($h)){throw 'Native maximize did not maximize exact UI'}
 [OuzenChromeProbe]::SysCommand($h,0xF120); Start-Sleep -Milliseconds 350
 if([OuzenChromeProbe]::IsZoomed($h)){throw 'Native restore did not restore exact UI'}
 [OuzenChromeProbe]::SysCommand($h,0xF020); Start-Sleep -Milliseconds 350
 if(-not [OuzenChromeProbe]::IsIconic($h)){throw 'Native minimize did not minimize exact UI'}
}finally{
 [OuzenChromeProbe]::SysCommand($h,0xF120);Start-Sleep -Milliseconds 350
}
if([OuzenChromeProbe]::IsZoomed($h) -or [OuzenChromeProbe]::IsIconic($h)){throw 'Window left minimized/maximized'}
if($CheckActualDrag){
 # Only run in the disposable interactive test desktop once foreground is confirmed.
 $null=[OuzenChromeProbe]::SetForegroundWindow($h)
 Start-Sleep -Milliseconds 250
 if([OuzenChromeProbe]::GetForegroundWindow() -ne $h){throw 'Candidate not foreground; do not send global mouse input'}
 $original=New-Object OuzenChromeProbe+Rect
 $null=[OuzenChromeProbe]::GetWindowRect($h,[ref]$original)
 $cursor=New-Object OuzenChromeProbe+Point
 $null=[OuzenChromeProbe]::GetCursorPos([ref]$cursor)
 $dragX=[int](($original.Left+$original.Right)/2)
 $dragY=[int]($original.Top+$captionDepth*.64)
 if([OuzenChromeProbe]::Hit($h,$dragX,$dragY) -ne 2){throw 'Refuse drag on non-caption'}
 try{
  $null=[OuzenChromeProbe]::SetCursorPos($dragX,$dragY)
  [OuzenChromeProbe]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
  Start-Sleep -Milliseconds 100
  foreach($delta in @(12,24,36,48,60)){
   $null=[OuzenChromeProbe]::SetCursorPos($dragX+$delta,$dragY+20)
   Start-Sleep -Milliseconds 35
  }
 } finally {
   [OuzenChromeProbe]::mouse_event(4,0,0,0,[UIntPtr]::Zero)
   $null=[OuzenChromeProbe]::SetCursorPos($cursor.X,$cursor.Y)
 }
 Start-Sleep -Milliseconds 200
 $moved=New-Object OuzenChromeProbe+Rect
 $null=[OuzenChromeProbe]::GetWindowRect($h,[ref]$moved)
 if([Math]::Abs($moved.Left-$original.Left) -lt 12 -and [Math]::Abs($moved.Top-$original.Top) -lt 12){throw 'Actual mouse drag did not move candidate'}
 Write-Host 'Actual caption mouse drag moved exact candidate'
}
Write-Host "PASS desktop chrome native caption/commands and actual rendered navigation side ($Arabic)"
