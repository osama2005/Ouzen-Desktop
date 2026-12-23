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
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;
public static class PackBTestNative {
  delegate bool EnumProc(IntPtr h,IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc fn,IntPtr lp);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int n);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint pid);
  public static IntPtr[] Owned(int pid){
    var found=new List<IntPtr>();
    EnumWindows((h,l)=>{uint p;GetWindowThreadProcessId(h,out p);if(p==(uint)pid&&IsWindowVisible(h))found.Add(h);return true;},IntPtr.Zero);
    return found.ToArray();
  }
  public static void FocusOwned(IntPtr h,int pid){
    uint p;GetWindowThreadProcessId(h,out p);if(p!=(uint)pid||!IsWindowVisible(h))throw new InvalidOperationException("Wrong UI owner");
    ShowWindow(h,3);SetForegroundWindow(h);
  }
  static void ReadExact(Stream pipe,byte[] buffer,CancellationToken token){
    int off=0;while(off<buffer.Length){int n=pipe.ReadAsync(buffer,off,buffer.Length-off,token).GetAwaiter().GetResult();if(n<=0)throw new IOException("IPC truncated");off+=n;}
  }
  public static string Ask(string expected,string request){
    var name="Ouzen.Desktop.1."+WindowsIdentity.GetCurrent().User.Value+"."+Process.GetCurrentProcess().SessionId;
    using(var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15)))
    using(var pipe=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)){
      pipe.Connect(4000);
      uint pid;if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out pid))throw new IOException("IPC identity unavailable");
      using(var p=Process.GetProcessById((int)pid)){
        if(!String.Equals(p.MainModule.FileName,expected,StringComparison.OrdinalIgnoreCase))throw new UnauthorizedAccessException("Unexpected native engine");
      }
      byte[] bytes=Encoding.UTF8.GetBytes(request);if(bytes.Length>4194304)throw new IOException("Fixture request too large");
      var header=BitConverter.GetBytes(bytes.Length);
      pipe.WriteAsync(header,0,header.Length,timeout.Token).GetAwaiter().GetResult();
      pipe.WriteAsync(bytes,0,bytes.Length,timeout.Token).GetAwaiter().GetResult();
      ReadExact(pipe,header,timeout.Token);int length=BitConverter.ToInt32(header,0);
      if(length<1||length>8388608)throw new IOException("Invalid IPC frame");
      var result=new byte[length];ReadExact(pipe,result,timeout.Token);
      pipe.WriteAsync(new byte[]{1},0,1,timeout.Token).GetAwaiter().GetResult();
      return Encoding.UTF8.GetString(result);
    }
  }
}
'@
function Wait-Exact([scriptblock]$Check,[string]$Why,[int]$Seconds=20){
 $deadline=[DateTime]::UtcNow.AddSeconds($Seconds)
 do{if(& $Check){return};Start-Sleep -Milliseconds 150}while([DateTime]::UtcNow-lt$deadline)
 throw $Why
}
function Exact-Process([string]$Name,[string]$Path){
 $items=@(Get-Process -Name $Name -ErrorAction SilentlyContinue)
 if(!$items.Count){return $null}
 if($items.Count-ne 1-or!$items[0].Path-or![string]::Equals($items[0].Path,$Path,[StringComparison]::OrdinalIgnoreCase)){throw "Unexpected executable: $Name"}
 return $items[0]
}
function Ui { Exact-Process 'Ouzen.Desktop.UI' $expectedUi }
function Core { Exact-Process 'Ouzen.Desktop.Core' $expectedCore }
function Ask([hashtable]$message){
 if(!(Core)){throw 'Exact native core not running'}
 $reply=[PackBTestNative]::Ask($expectedCore,($message|ConvertTo-Json -Depth 60 -Compress))|ConvertFrom-Json -AsHashtable
 if($reply.error){throw "Native candidate error: $($reply.error)"}
 return $reply
}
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
function Assert-Title([string]$Title){
 [void](Exact-Control $Title -Seconds 12)
}
function Assert-CardText([string]$Header,[string]$Expected){
 $node=(Exact-Control $Header).Element
 $walk=[System.Windows.Automation.TreeWalker]::RawViewWalker
 $parent=$walk.GetParent($node)
 $condition=[System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty,[System.Windows.Automation.ControlType]::Text)
 for($i=0;$parent-and$i-lt 3;$i++){
  if($parent.Current.ProcessId-ne(Ui).Id){break}
  foreach($text in $parent.FindAll($Tree::Descendants,$condition)){
   if($text.Current.ProcessId-eq(Ui).Id-and$text.Current.Name.Contains($Expected)){return}
  }
  $parent=$walk.GetParent($parent)
 }
 throw "Actual scoped overview card lacks expected text: $Header / $Expected"
}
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
  $reply=Ask @{cmd='get'}
  $screens=@($reply.displays)
  $screens.Count-gt 0-and@($screens|Where-Object{![string]::Equals($_.current,$Path,[StringComparison]::OrdinalIgnoreCase)}).Count-eq 0
 } "Actual native wallpaper did not match $Label" $Seconds
 Write-Host "PASS actual native wallpaper $Label (GetWallpaper-backed engine display readings)"
}
function Set-Engine([scriptblock]$Mutation){
 # Fixture-only native policy test. Read the exact current revision and save
 # via the real candidate engine, never edit its on-disk file while running.
 $actual=Ask @{cmd='get'}
 $copy=(Canon $actual.state)|ConvertFrom-Json -AsHashtable
 & $Mutation $copy
 [void](Ask @{cmd='save';revision=$actual.revision;state=$copy;value=$false})
}
function Set-Safe([bool]$Enabled){
 $actual=Ask @{cmd='get'}
 $reply=Ask @{cmd='safe';revision=$actual.revision;value=$Enabled}
 if([bool]$reply.safe-ne$Enabled){throw 'Actual native safe mode failed to change'}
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
  $seed.timeAppearance=@{enabled=$false;start=(($minute+1439)%1440);end=(($minute+2)%1440);
   day=@{wallpaper=$day;theme=@{name='Minimal White';appearance='light';bg='#FFFFFF';fg='#152031';accent='#215F9F'}};
   night=@{wallpaper=$night;theme=@{name='Pure Black';appearance='dark';bg='#000000';fg='#F4F5F7';accent='#6090DB'}}}
 }
 [IO.File]::WriteAllText($settings,(Canon $seed),$utf8)
 $seeded=$true
 $baseline=Canon (Read-Settings)
 Open-Exact
 switch($Part){
 'Theme'{
  $imageSha=(Get-FileHash -LiteralPath $day -Algorithm SHA256).Hash
  Nav 'themes'
  $create=L 'Create colors from wallpaper' 'إنشاء ألوان من الخلفية'
  $preview=L 'Preview colors' 'معاينة الألوان'
  $previewTitle=L 'Preview generated theme' 'معاينة الثيم المستخرج'
  Press $create;Assert-Title (L 'Create theme from wallpaper' 'إنشاء ثيم من الخلفية')
  Press $preview;Assert-Title $previewTitle
  Press (L 'Cancel' 'إلغاء')
  if((Read-Theme)-or(Get-FileHash -LiteralPath $day -Algorithm SHA256).Hash-cne$imageSha){throw 'Cancelled preview unexpectedly wrote theme or changed image'}
  Assert-SavedUnchanged $baseline @('widgets','walls','theme','appearance','accent')
  Write-Host 'PASS actual local image color preview then Cancel, no data changes'
  Press $create;Press $preview;Assert-Title $previewTitle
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
  Assert-Title (L 'Appearance schedule' 'جدولة المظهر')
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
  # Native candidate policy fixture only: enable a high-priority time rule
  # through authenticated real IPC, no direct writes to running settings.
  Set-Engine {param($copy);$minute=(Get-Date).Hour*60+(Get-Date).Minute;$copy.rules=@(@{trigger='time';start=(($minute+1439)%1440);end=(($minute+10)%1440);profile=$profileName;priority=999;enabled=$true})}
  Wait-Wall $override 'actual matching custom-profile precedence'
  if((Ask @{cmd='get'}).active-cne$profileName){throw 'Native active profile did not become exact custom fixture'}
  Set-Engine {param($copy);$copy.rules=@();$copy.profile='desktop'}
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
  Assert-Title (L 'Restore Ouzen''s built-in shortcut assignments?' 'استعادة تعيينات اختصارات أوزن الافتراضية؟')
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
  $m=(Ask @{cmd='metrics'}).metrics
  foreach($name in @('batteryPresence','battery','powerSource','seconds')){if(!$m.Contains($name)){throw "Missing actual Windows metric field $name"}}
  if([int]$m.batteryPresence-eq 0){Assert-CardText (L 'Battery & power' 'البطارية والطاقة') (L 'No battery detected' 'لم تُرصد بطارية')}
  elseif([int]$m.battery-lt 0){Assert-CardText (L 'Battery & power' 'البطارية والطاقة') '—';Write-Host 'PASS actual overview card marks unavailable battery reading'}
  elseif([int]$m.battery-gt 100){throw 'Impossible native battery percentage'}else{Assert-CardText (L 'Battery & power' 'البطارية والطاقة') ([string]$m.battery+'%')}
  if($m.Contains('rx')-xor$m.Contains('tx')){throw 'One-sided interface totals unexpectedly reported'}
  if($m.Contains('rx')-and([double]$m.rx-lt 0-or[double]$m.tx-lt 0-or[string]::IsNullOrWhiteSpace($m.adapter))){throw 'Invalid native interface totals'}
  foreach($drive in @($m.drives)){if([double]$drive.free-lt 0-or[double]$drive.size-lt[double]$drive.free){throw 'Invalid actual drive size/free values'}}
  $note=L 'Live readings from Windows only. Network totals are for active physical network interfaces (LAN included), not Internet-only data, and are not a billing meter. A dash means unavailable.' 'قراءات حيّة من ويندوز فقط. إجمالي الشبكة للواجهات المادية النشطة (يشمل الشبكة المحلية)، وليس استهلاك الإنترنت وحده ولا مقياس فوترة. الشرطة تعني قراءة غير متوفّرة.'
  Assert-Title $note
  Write-Host "PASS actual overview headings and local-only LAN-inclusive explanation, native metric shape; battery presence=$($m.batteryPresence), interface total pair=$($m.Contains('rx')), local drives=$(@($m.drives).Count)"
 }
 }
 Write-Host "PASS exact Pack B external $Part / $Language"
}
finally{
 if($seeded-and(Core)){
  try{
   [void](Ask @{cmd='exit'})
   Wait-Exact {!(Core)-and!(Ui)-and!(Test-Path -LiteralPath (Join-Path $state 'running.lock'))} 'Owned candidate normal cleanup failed' 30
  }catch{Write-Host "Owned candidate cleanup failed: $_";throw}
 }
 # Keep fresh-profile settings and logs for CI evidence. Synthetic files are
 # only removed after successful normal shutdown (no active wallpaper owner).
 if(!(Core)-and(Test-Path -LiteralPath $fixture)){Remove-Item -LiteralPath $fixture -Recurse -Force}
}
