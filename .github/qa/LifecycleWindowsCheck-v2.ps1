# Exact runtime acceptance for disposable GitHub-hosted Windows workers only.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$AppDir)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Disposable GitHub-hosted Windows runner required' }
$AppDir = (Resolve-Path -LiteralPath $AppDir).Path
$launcherPath = Join-Path $AppDir 'OuzenDesktop.exe'
$corePath = Join-Path $AppDir 'Ouzen.Desktop.Core.exe'
$uiPath = Join-Path $AppDir 'Ouzen.Desktop.UI.exe'
foreach ($file in @($launcherPath,$corePath,$uiPath)) { if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Candidate binary missing: $file" } }
if (Get-Process -Name 'OuzenDesktop','Ouzen.Desktop.Core','Ouzen.Desktop.UI' -ErrorAction SilentlyContinue) { throw 'Existing Ouzen process; refusing fixture' }
if ($env:OUZEN_CHECK_UI -or $env:OUZEN_CHECK_NOTICE) { throw 'Remove other UI fixture hooks' }
$stateDir = Join-Path $env:LOCALAPPDATA 'OuzenDesktop'
$settingsFile = Join-Path $stateDir 'settings.json'
if (Test-Path -LiteralPath $stateDir) { throw 'Use a fresh disposable profile; do not overwrite settings' }
$runKey = 'Software\Microsoft\Windows\CurrentVersion\Run'
$runName = 'OuzenDesktop'
$expected = '"' + $corePath + '" --startup'
function Read-Run {
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($runKey)
    if ($null -eq $key) { return $null }
    try {
        $entryValue = $key.GetValue($runName, $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
        if ($null -eq $entryValue) { return $null }
        if ($entryValue -isnot [string] -or $key.GetValueKind($runName) -ne [Microsoft.Win32.RegistryValueKind]::String) { throw 'Unexpected non-string startup entry' }
        return $entryValue
    } finally { $key.Dispose() }
}
$baseline = Read-Run
if ($null -ne $baseline -and $baseline -cne $expected) { throw 'Refusing to replace an unrelated startup baseline' }
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class OuzenLifeWin {
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls,string caption);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr wnd, out uint pid);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr wnd,uint msg,IntPtr w,IntPtr l);
  [StructLayout(LayoutKind.Sequential)] struct GUI {
    public int cbSize; public uint flags; public IntPtr active, focus, capture, menuOwner, moveSize, caret;
    public int left,top,right,bottom;
  }
  [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref GUI gui);
  public static bool OwnMenu(IntPtr wnd) {
    uint id; uint thread=GetWindowThreadProcessId(wnd,out id);
    GUI data=new GUI(); data.cbSize=Marshal.SizeOf<GUI>();
    return thread!=0 && GetGUIThreadInfo(thread,ref data) && (data.flags & 0x1C)!=0 && data.menuOwner==wnd;
  }
  public static bool IsOwned(IntPtr wnd,uint expected) {
    uint id; return wnd!=IntPtr.Zero && GetWindowThreadProcessId(wnd,out id)!=0 && id==expected;
  }
}
'@
function Wait-Value([scriptblock]$check,[string]$reason,[int]$loops=120) {
    for ($idx=0; $idx -lt $loops; $idx++) {
        $found=& $check
        if ($found) { return $found }
        Start-Sleep -Milliseconds 250
    }
    throw $reason
}
function Candidate([string]$name,[string]$path) {
    $procs=@(Get-Process -Name $name -ErrorAction SilentlyContinue)
    if ($procs.Count -gt 1) { throw "Duplicate $name" }
    if ($procs.Count -eq 0) { return $null }
    if ($procs[0].Path -ine $path) { throw "Wrong process path for $name" }
    return $procs[0]
}
function Get-Full {
    $p=Candidate 'Ouzen.Desktop.UI' $uiPath
    if ($null -eq $p) { return $null }
    $p.Refresh()
    if ($p.MainWindowHandle -ne [IntPtr]::Zero -and $p.MainWindowTitle -eq 'Ouzen Desktop' -and $p.Responding) { return $p }
    return $null
}
function Start-Full {
    Start-Process -FilePath $launcherPath -ArgumentList 'settings','--full' | Out-Null
    $owned=Wait-Value {Get-Full} 'No actual Settings window'
    Ensure-General $owned
    return $owned
}
function Get-Core { Candidate 'Ouzen.Desktop.Core' $corePath }
function Core-Window($coreProcess) {
    $hw=[OuzenLifeWin]::FindWindow('Ouzen.Desktop.Engine','Ouzen Engine')
    if (![OuzenLifeWin]::IsOwned($hw,[uint32]$coreProcess.Id)) { throw 'Core window not owned by candidate' }
    return $hw
}
function Named-Pattern($root,[string]$name,$pattern,[int]$ownerId) {
    $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,$name)
    $hits=$root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$condition)
    $unique=@{}
    foreach ($raw in $hits) {
        $element=$raw
        for ($depth=0; $depth -lt 5 -and $null -ne $element; $depth++) {
            if ($element.Current.ProcessId -ne $ownerId) { break }
            $pat=$null
            if ($element.Current.IsEnabled -and $element.TryGetCurrentPattern($pattern,[ref]$pat)) {
                $runtime=($element.GetRuntimeId() -join ',')
                $unique[$runtime]=@{Element=$element; Pattern=$pat}
                break
            }
            $element=[System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($element)
        }
    }
    if ($unique.Count -gt 1) { throw "Ambiguous candidate control: $name" }
    if ($unique.Count -eq 1) { return @($unique.Values)[0] }
    return $null
}
function UI-Pattern($uiProcess,[string]$name,$pattern) {
    $uiProcess.Refresh()
    if ($uiProcess.HasExited -or ![OuzenLifeWin]::IsOwned($uiProcess.MainWindowHandle,[uint32]$uiProcess.Id)) { throw 'Candidate UI process exited or lost window' }
    return (Named-Pattern ([System.Windows.Automation.AutomationElement]::FromHandle($uiProcess.MainWindowHandle)) $name $pattern $uiProcess.Id)
}
function Find-UI($uiProcess,[string]$name,$pattern) {
    return (Wait-Value {
        try { UI-Pattern $uiProcess $name $pattern }
        catch [System.Windows.Automation.ElementNotAvailableException] { $null }
    } "No unique owned UI control: $name")
}
function Scroll-Control($control) {
    $scroll=$null
    if ($control.Element.Current.IsOffscreen -and $control.Element.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scroll)) { $scroll.ScrollIntoView() }
}
function Click-UI($uiProcess,[string]$name) {
    $control=Find-UI $uiProcess $name ([System.Windows.Automation.InvokePattern]::Pattern)
    Scroll-Control $control
    $control.Pattern.Invoke()
}
# Launcher navigation is asynchronous when tray Open has just created the
# candidate Home page. Require actual owned Settings/General, never guess an
# Exit button or send a command to the engine as a substitute for UI.
function Ensure-General($uiProcess) {
    $invoke=[System.Windows.Automation.InvokePattern]::Pattern
    $toggle=[System.Windows.Automation.TogglePattern]::Pattern
    function General-Ready {
        try {
            (UI-Pattern $uiProcess 'Start with Windows' $toggle) -and (UI-Pattern $uiProcess 'Exit Ouzen completely' $invoke)
        } catch [System.Windows.Automation.ElementNotAvailableException] { $false }
    }
    if (General-Ready) { return }
    $nav=Wait-Value {
        try {
            $uiProcess.Refresh()
            if ($uiProcess.HasExited -or ![OuzenLifeWin]::IsOwned($uiProcess.MainWindowHandle,[uint32]$uiProcess.Id)) { throw 'Settings target lost exact UI identity' }
            $root=[System.Windows.Automation.AutomationElement]::FromHandle($uiProcess.MainWindowHandle)
            if (!$root -or $root.Current.ProcessId -ne $uiProcess.Id) { throw 'Foreign Settings navigation root' }
            $cond=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::AutomationIdProperty,'Ouzen.Nav.settings')
            $hits=@($root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$cond))
            if ($hits.Count -gt 1) { throw 'Ambiguous owned Settings navigation button' }
            if ($hits.Count -eq 1 -and $hits[0].Current.ProcessId -eq $uiProcess.Id -and $hits[0].Current.IsEnabled) {
                $pat=$null
                if ($hits[0].TryGetCurrentPattern($invoke,[ref]$pat)) { return @{Element=$hits[0];Pattern=$pat} }
            }
        } catch [System.Windows.Automation.ElementNotAvailableException] {}
        return $null
    } 'No exact owned Settings navigation button'
    Scroll-Control $nav
    $nav.Pattern.Invoke()
    # Settings may default to General; if not, select its exact real button.
    $route=Wait-Value {
        if (General-Ready) { return 'ready' }
        try {
            if (UI-Pattern $uiProcess 'General' $invoke) { return 'general' }
        } catch [System.Windows.Automation.ElementNotAvailableException] {}
        return $null
    } 'Actual Settings page did not render General controls'
    if ($route -eq 'general') {
        Click-UI $uiProcess 'General'
    }
    $null=Wait-Value { General-Ready } 'Actual General page did not render startup and Exit controls'
    Write-Host 'Confirmed actual candidate-owned Settings > General route via Settings navigation'
}
function Toggle-UI($uiProcess,[string]$name,[bool]$desired) {
    $control=Find-UI $uiProcess $name ([System.Windows.Automation.TogglePattern]::Pattern)
    Scroll-Control $control
    $on=$control.Pattern.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On
    if ($on -ne $desired) { $control.Pattern.Toggle() }
    $null=Wait-Value {
        $updated=UI-Pattern $uiProcess $name ([System.Windows.Automation.TogglePattern]::Pattern)
        $updated -and (($updated.Pattern.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On) -eq $desired)
    } "Toggle didn't change: $name" 40
}
function Save-Login($uiProcess,[bool]$enabled) {
    Toggle-UI $uiProcess 'Start with Windows' $enabled
    $togglePattern=[System.Windows.Automation.TogglePattern]::Pattern
    $before=Find-UI $uiProcess 'Start with Windows' $togglePattern
    $beforeId=($before.Element.GetRuntimeId() -join ',')
    if(!$beforeId){throw 'Unable to identify exact pre-save startup control'}
    Click-UI $uiProcess 'Save settings'
    $null=Wait-Value {
        try {
            $s=Get-Content -LiteralPath $settingsFile -Raw | ConvertFrom-Json
            $registration=Read-Run
            (($null -ne $s.startup) -and ([bool]$s.startup -eq $enabled)) -and
              ($(if($enabled){$registration -ceq $expected}else{$null -eq $registration}))
        } catch { $false }
    } "Startup settings/Run entry mismatch (enabled=$enabled)" 80
    # Disk and registry can commit before the actual async Save finishes Draw().
    # Do not interact with the previous Settings draft/control in that interval.
    $fresh=Wait-Value {
        try {
            $current=UI-Pattern $uiProcess 'Start with Windows' $togglePattern
            if(!$current){return $null}
            $id=($current.Element.GetRuntimeId() -join ',')
            if(!$id){return $null}
            $invalidated=$false
            try {$null=$before.Element.Current.ProcessId} catch [System.Windows.Automation.ElementNotAvailableException] { $invalidated=$true }
            if(($id -ne $beforeId -or $invalidated) -and (($current.Pattern.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On) -eq $enabled)){
                return $current
            }
        }catch [System.Windows.Automation.ElementNotAvailableException] {}
        return $null
    } "Startup persisted but actual owned Settings redraw/fresh toggle not ready (enabled=$enabled)" 120
    # A short bounded post-redraw settling period keeps the next action out of
    # the Save callback's busy/finally window. Still verify actual persisted/UI state.
    Start-Sleep -Milliseconds 1500
    $null=Wait-Value {
        $s=Get-Content -LiteralPath $settingsFile -Raw | ConvertFrom-Json
        $registration=Read-Run
        try {
            $current=UI-Pattern $uiProcess 'Start with Windows' $togglePattern
            $current -and (($current.Pattern.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On) -eq $enabled) -and
              ($null -ne $s.startup) -and ([bool]$s.startup -eq $enabled) -and
              ($(if($enabled){$registration -ceq $expected}else{$null -eq $registration}))
        }catch [System.Windows.Automation.ElementNotAvailableException] {$false}
    } "Startup persisted/UI readback no longer agrees after actual redraw (enabled=$enabled)" 40
    Write-Host "Confirmed fresh Settings control and persisted startup readback after save (enabled=$enabled)"
    Write-Host "PASS actual startup toggle/save, exact HKCU registration enabled=$enabled"
}
# Wait for the real close outcome. Save/write readback can precede the end of
# the UI's async Save/Draw action; the product intentionally refuses a close
# while busy. Retry once only after observing its exact candidate-owned banner.
function Request-NativeClose($uiProcess) {
    Start-Sleep -Milliseconds 1500
    for ($attempt=0; $attempt -lt 2; $attempt++) {
        $uiProcess.Refresh()
        if ($uiProcess.HasExited -or !(Get-Full) -or ![OuzenLifeWin]::IsOwned($uiProcess.MainWindowHandle,[uint32]$uiProcess.Id)) {
            throw 'Expected exact live UI before native close'
        }
        if (!$uiProcess.CloseMainWindow()) { throw 'Native window close request failed' }
        $result=Wait-Value {
            $uiProcess.Refresh()
            if ($uiProcess.HasExited) { return 'closed' }
            try {
                if (![OuzenLifeWin]::IsOwned($uiProcess.MainWindowHandle,[uint32]$uiProcess.Id)) { return $null }
                $ownedRoot=[System.Windows.Automation.AutomationElement]::FromHandle($uiProcess.MainWindowHandle)
                if (!$ownedRoot -or $ownedRoot.Current.ProcessId -ne $uiProcess.Id) { return $null }
                $cancel=UI-Pattern $uiProcess 'Cancel' ([System.Windows.Automation.InvokePattern]::Pattern)
                if ($cancel) {
                    $warning=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,'The notification icon is unavailable. Close the interface anyway? You can reopen Ouzen from the Start menu or shortcut.')
                    if ($ownedRoot.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$warning)) { return 'refused' }
                }
                if ($attempt -eq 0) {
                    $busyMessage=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,'Wait for the current action to finish, then close the window.')
                    $busyBanner=$ownedRoot.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$busyMessage)
                    if ($busyBanner -and $busyBanner.Current.ProcessId -eq $uiProcess.Id -and !$busyBanner.Current.IsOffscreen) {
                        return 'busy'
                    }
                }
            } catch [System.Windows.Automation.ElementNotAvailableException] { }
            return $null
        } 'Closing UI neither closed to tray nor showed its safety dialog'
        if ($result -ne 'busy') { return $result }
        Write-Host 'Observed exact owned busy-refusal banner after save; allowing bounded time to finish before retrying native close'
        Start-Sleep -Milliseconds 2500
    }
    throw 'Native close remained unresolved following the observed busy refusal'
}
function Check-Exit($coreProcess) {
    if (!$coreProcess.WaitForExit(15000)) { throw 'Engine failed to exit normally' }
    $null=Wait-Value { !(Test-Path -LiteralPath (Join-Path $stateDir 'running.lock')) -and !(Candidate 'Ouzen.Desktop.UI' $uiPath) } 'Engine lock or UI remained after true Exit'
}
New-Item -ItemType Directory -Path $stateDir | Out-Null
@{schema=1; lang='en'; profile='desktop'; theme='Ouzen Blue'; walls=@{}; widgets=@(); docks=@(); groups=@(); rules=@();
  startup=($null -ne $baseline); minimized=$true; tray=$true; confirmExit=$false; githubUpdates=$false;
  automatic=$false } | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath $settingsFile -Encoding utf8NoBOM
try {
    $full=Start-Full
    $engine=Wait-Value {Get-Core} 'No exact engine'
    # If an exact owned registration pre-existed, first turn it off through UI.
    if ($null -ne $baseline) { Save-Login $full $false }
    Save-Login $full $true
    Save-Login $full $false
    # The engine authenticates IPC by actual executable path. Observe the
    # real WinUI close operation, not a privileged external pipe probe.
    $closeResult=Request-NativeClose $full
    if ($closeResult -eq 'closed') {
        if (!$full.WaitForExit(15000) -or $engine.HasExited -or !(Test-Path -LiteralPath (Join-Path $stateDir 'running.lock'))) { throw 'Close-to-tray did not keep the same engine alive' }
        Write-Host 'PASS actual full window close releases WinUI and retains native engine'
        $engineHwnd=Core-Window $engine
        if (![OuzenLifeWin]::PostMessage($engineHwnd,0x8003,[IntPtr]1,[IntPtr]0x0203)) { throw 'Tray Open callback not delivered' }
        $reopened=Wait-Value {Get-Full} 'Native tray callback did not reopen the UI'
        if ($reopened.Id -eq $full.Id -or (Get-Core).Id -ne $engine.Id) { throw 'Invalid tray reopen identity' }
        Write-Host 'PASS real notification Open callback reopens a new interface of the same engine (not an Explorer icon mouse test)'
        # Try the genuine owner-drawn native tray menu if Windows exposes an
        # accessible exact Exit command. Do not send blind global key presses.
        if (![OuzenLifeWin]::PostMessage($engineHwnd,0x8003,[IntPtr]1,[IntPtr]0x0205)) { throw 'Tray menu callback not delivered' }
        Start-Sleep -Milliseconds 500
        $nativeExit=$null
        if ([OuzenLifeWin]::OwnMenu($engineHwnd)) {
            $condition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ProcessIdProperty,[int]$engine.Id)
            $owned=[System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children,$condition)
            foreach ($window in $owned) {
                $item=Named-Pattern $window 'Exit and restore' ([System.Windows.Automation.InvokePattern]::Pattern) $engine.Id
                if ($null -ne $item -and !$item.Element.Current.IsOffscreen) {
                    if ($null -ne $nativeExit) { throw 'Ambiguous native tray Exit' }
                    $nativeExit=$item
                }
            }
        }
        if ($null -ne $nativeExit) {
            $nativeExit.Pattern.Invoke()
            Check-Exit $engine
            Write-Host 'PASS actual accessible native tray Exit command, engine and interface stop'
        } else {
            [void][OuzenLifeWin]::PostMessage($engineHwnd,0x001F,[IntPtr]::Zero,[IntPtr]::Zero)
            $null=Wait-Value { ![OuzenLifeWin]::OwnMenu($engineHwnd) } 'Could not dismiss candidate tray menu' 40
            $full=Start-Full
            Click-UI $full 'Exit Ouzen completely'
            Check-Exit $engine
            Write-Host 'PASS actual explicit Settings Exit; native owner-drawn menu Exit not exposed by UI Automation'
        }
    } else {
        Click-UI $full 'Cancel'
        if ($full.HasExited -or $engine.HasExited) { throw 'Tray failure did not preserve window and engine' }
        Write-Host 'PASS safe refusal after missing notification icon; successful tray close/reopen cannot be verified on this Windows session'
        Click-UI $full 'Exit Ouzen completely'
        Check-Exit $engine
        Write-Host 'PASS actual explicit Exit after tray failure'
    }
    # Execute the exact login command entry point, not a real logoff/logon.
    $engine=Start-Process -FilePath $corePath -ArgumentList '--startup' -PassThru
    $engineHwnd=Wait-Value {
        try {
            if (Test-Path -LiteralPath (Join-Path $stateDir 'running.lock')) { Core-Window $engine }
        } catch { $null }
    } 'Login engine did not become ready'
    Start-Sleep -Seconds 5
    if ((Candidate 'OuzenDesktop' $launcherPath) -or (Candidate 'Ouzen.Desktop.UI' $uiPath)) {
        $full=Wait-Value {Get-Full} 'Login exposed a launcher but no visible full UI'
        if ($engine.HasExited) {throw 'Login engine exited'}
        Write-Host 'PASS exact --startup launched a visible fallback interface; minimized startup unavailable in this Windows session'
    } else {
        if ($engine.HasExited) {throw 'Login engine exited'}
        if (![OuzenLifeWin]::PostMessage($engineHwnd,0x8003,[IntPtr]1,[IntPtr]0x0203)) { throw 'Login tray Open callback failed' }
        $full=Wait-Value {Get-Full} 'Login engine could not reopen UI through its actual tray callback'
        if ((Get-Core).Id -ne $engine.Id) { throw 'Login Open started another engine' }
        Write-Host 'PASS exact --startup leaves native engine running without a UI and real tray Open callback works (not an Explorer icon mouse test or actual Windows sign-in)'
    }
    # We already have the actual UI reopened by the exact login engine.
    # Navigate within that same window, not another racing launcher request.
    $candidate=Get-Full
    if (!$candidate -or $candidate.Id -ne $full.Id -or (Get-Core).Id -ne $engine.Id) { throw 'Unexpected login-reopened process identity' }
    Ensure-General $full
    Click-UI $full 'Exit Ouzen completely'
    Check-Exit $engine
    Write-Host 'PASS actual login-reopened UI Settings Exit stops the same native engine'
    # Close behavior can be explicitly switched to true application exit.
    $full=Start-Full
    $engine=Wait-Value {Get-Core} 'Engine missing for close-exits check'
    Toggle-UI $full 'Close window to tray (keep desktop features running)' $false
    Click-UI $full 'Save settings'
    $null=Wait-Value { try { (Get-Content -LiteralPath $settingsFile -Raw | ConvertFrom-Json).tray -eq $false } catch {$false} } 'Close behavior not saved'
    if ((Request-NativeClose $full) -ne 'closed') { throw 'True Exit preference did not close the owned UI' }
    Check-Exit $engine
    Write-Host 'PASS actual close-to-exit preference stops the engine'
} finally {
    # Exact candidate only; never stop another process or touch another Run value.
    try {
        $active=Get-Core
        if ($active) {
            [void][OuzenLifeWin]::PostMessage((Core-Window $active),0x0010,[IntPtr]::Zero,[IntPtr]::Zero)
            if (!$active.WaitForExit(15000)) { Write-Warning 'Candidate engine did not exit in cleanup' }
        }
    } finally {
        $now=Read-Run
        if ($null -eq $now -or $now -ceq $expected) {
            if ($null -eq $baseline -and $null -ne $now) {
                $key=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($runKey,$true)
                try { $key.DeleteValue($runName,$false) } finally {$key.Dispose()}
            } elseif ($null -ne $baseline -and $null -eq $now) {
                $key=[Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($runKey)
                try {$key.SetValue($runName,$baseline,[Microsoft.Win32.RegistryValueKind]::String)} finally {$key.Dispose()}
            }
        } else { throw 'Registry changed outside fixture; preserved unexpected value' }
        if ((Read-Run) -cne $baseline) { throw 'Startup baseline not restored' }
    }
}
Write-Host 'PASS disposable Windows lifecycle acceptance, startup registry baseline restored'
