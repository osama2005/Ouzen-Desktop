[CmdletBinding()]
param([Parameter(Mandatory=$true)][ValidateRange(1,2147483647)][int]$UiProcessId)
$ErrorActionPreference='Stop'
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:GITHUB_ACTIONS -ne 'true'){
    throw 'Quick search UI fixture is restricted to the disposable hosted CI desktop.'
}
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$Automation=[System.Windows.Automation.AutomationElement]
$Tree=[System.Windows.Automation.TreeScope]
$expected='settings.general'
$fav=Join-Path $env:LOCALAPPDATA 'OuzenDesktop/quick-favorites.json'
$hadFile=Test-Path -LiteralPath $fav
function Read-Favorites {
    if (!(Test-Path -LiteralPath $fav)){return}
    @(Get-Content -LiteralPath $fav -Raw|ConvertFrom-Json)
}
if(@(Read-Favorites).Count -ne 0){throw 'Expected an unmodified disposable favorite profile'}

function Get-IdNow([string]$id,[switch]$AllowOffscreen){
    $pidCondition=[System.Windows.Automation.PropertyCondition]::new($Automation::ProcessIdProperty,$UiProcessId)
    $idCondition=[System.Windows.Automation.PropertyCondition]::new($Automation::AutomationIdProperty,$id)
    $ownedId=[System.Windows.Automation.AndCondition]::new($pidCondition,$idCondition)
    try {
        $tops=$Automation::RootElement.FindAll($Tree::Children,$pidCondition)
        foreach($top in $tops){
            if($top.Current.AutomationId -eq $id -and ($AllowOffscreen -or !$top.Current.IsOffscreen)){return $top}
            foreach($node in $top.FindAll($Tree::Descendants,$ownedId)){
                if($AllowOffscreen -or !$node.Current.IsOffscreen){return $node}
            }
        }
    } catch [System.Windows.Automation.ElementNotAvailableException] {}
}
function Find-Id([string]$id,[int]$seconds=12,[switch]$AllowOffscreen){
    $end=[DateTime]::UtcNow.AddSeconds($seconds)
    do {
        $node=Get-IdNow $id -AllowOffscreen:$AllowOffscreen
        if($node){return $node}
        Start-Sleep -Milliseconds 100
    } while([DateTime]::UtcNow -lt $end)
    $presence=if($AllowOffscreen){'Owned'}else{'Visible'}
    throw "$presence automation control not found: $id"
}
function Find-Favorite {
    # Favorite is placed after the list in a separate outer ScrollViewer.
    # A real selected item is required even if the scroll viewport clips it.
    $dialog=Find-Id 'Ouzen.QuickSearch.Dialog'
    $selected=Find-Id ("Ouzen.QuickSearch.Result."+$expected) -AllowOffscreen
    $selection=$selected.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    if(!$selection.Current.IsSelected){throw 'Exact general-settings result is not selected'}
    $button=Get-IdNow 'Ouzen.QuickSearch.Favorite' -AllowOffscreen
    if($button -and !$button.Current.IsOffscreen -and $button.Current.IsEnabled){
        if($button.Current.ControlType -ne [System.Windows.Automation.ControlType]::Button){throw 'Favorite is not an owned button'}
        return $button
    }
    if($button){
        Write-Host ("Favorite UIA present; offscreen="+$button.Current.IsOffscreen+" enabled="+$button.Current.IsEnabled)
        $scrollItem=$null
        if($button.Current.IsOffscreen -and $button.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern,[ref]$scrollItem)){
            $scrollItem.ScrollIntoView()
            Start-Sleep -Milliseconds 200
            $button=Get-IdNow 'Ouzen.QuickSearch.Favorite'
            if($button -and $button.Current.IsEnabled -and $button.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button){return $button}
        }
    }else{Write-Host 'Favorite UIA not realized in current viewport'}
    # The query and favorite are children of the same ContentDialog content
    # stack. Discover that *owned* ancestor with ScrollPattern via the raw tree,
    # and refuse any scroll outside the exact dialog or inside the result list.
    $query=Find-Id 'Ouzen.QuickSearch.Query' -AllowOffscreen
    $dialogRuntime=$dialog.GetRuntimeId() -join ','
    $walker=[System.Windows.Automation.TreeWalker]::RawViewWalker
    $parent=$walker.GetParent($query)
    $scroll=$null
    $insideDialog=$false
    $resultsCondition=[System.Windows.Automation.PropertyCondition]::new($Automation::AutomationIdProperty,'Ouzen.QuickSearch.Results')
    for($i=0;$parent -and $i -lt 24;$i++){
        if($parent.Current.ProcessId -ne $UiProcessId){break}
        if(($parent.GetRuntimeId() -join ',') -ceq $dialogRuntime){$insideDialog=$true;break}
        if(!$scroll){
            $candidate=$null
            if($parent.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern,[ref]$candidate) -and
                $candidate.Current.VerticallyScrollable -and $parent.FindFirst($Tree::Descendants,$resultsCondition)){
                $scroll=$candidate
            }
        }
        $parent=$walker.GetParent($parent)
    }
    if(!$insideDialog -or !$scroll){throw 'No owned dialog content scroller containing query and results; Favorite unavailable'}
    Write-Host 'Revealing the selected result Favorite through its actual dialog scroll viewport'
    $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll,100)
    $button=Find-Id 'Ouzen.QuickSearch.Favorite' 5
    if(!$button.Current.IsEnabled -or $button.Current.ControlType -ne [System.Windows.Automation.ControlType]::Button){
        throw 'Revealed Favorite is not an enabled owned button'
    }
    return $button
}
function Invoke-Control($element) {
    if($element.Current.ProcessId -ne $UiProcessId -or !$element.Current.IsEnabled -or $element.Current.IsOffscreen){throw 'Control not visible, ready or owned by this process'}
    $pattern=$element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $pattern.Invoke()
}
function Search([string]$queryText) {
    $field=Find-Id 'Ouzen.QuickSearch.Query'
    if($field.Current.ProcessId -ne $UiProcessId){throw 'Unexpected query owner'}
    $pattern=$field.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    if($pattern.Current.IsReadOnly){throw 'Search query not editable'}
    $pattern.SetValue($queryText)
    Start-Sleep -Milliseconds 350
}
function Select-Result([string]$id) {
    $node=Find-Id ("Ouzen.QuickSearch.Result."+$id)
    if($node.Current.ProcessId -ne $UiProcessId){throw 'Unexpected result owner'}
    $select=$node.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    $select.Select()
    $end=[DateTime]::UtcNow.AddSeconds(3)
    do{
        $again=Get-IdNow ("Ouzen.QuickSearch.Result."+$id) -AllowOffscreen
        if($again){
            $current=$again.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
            if($current.Current.IsSelected){Write-Host "PASS exact search result selected: $id";return}
        }
        Start-Sleep -Milliseconds 100
    }while([DateTime]::UtcNow -lt $end)
    throw "Exact search result was not selected: $id"
}
function Wait-Favorites([bool]$pinned) {
    $end=[DateTime]::UtcNow.AddSeconds(8)
    do {
        $current=@(Read-Favorites)
        if(($current -contains $expected) -eq $pinned){
            $p=Find-Favorite
            if($p.Current.IsEnabled){return}
        }
        Start-Sleep -Milliseconds 100
    }while([DateTime]::UtcNow -lt $end)
    throw 'Favorite explicit action failed to persist'
}
function DialogButton([string[]]$labels){
    $dialog=Find-Id 'Ouzen.QuickSearch.Dialog'
    foreach($label in $labels){
        $condition=[System.Windows.Automation.PropertyCondition]::new($Automation::NameProperty,$label)
        $buttons=$dialog.FindAll($Tree::Descendants,$condition)
        foreach($btn in $buttons){
            if($btn.Current.ProcessId -eq $UiProcessId -and $btn.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button -and
                $btn.Current.IsEnabled -and !$btn.Current.IsOffscreen){return $btn}
        }
    }
    throw 'Dialog command unavailable'
}
try {
    Invoke-Control (Find-Id 'Ouzen.Toolbar.QuickSearch')
    Search 'اللُّغة'
    # Select the exact setting from the normalized Arabic search.
    Select-Result $expected
    $pin=Find-Favorite
    if($pin.Current.Name -notin @('Add to favorites','إضافة إلى المفضلة')){
        throw 'Selected result did not expose its actual pin action'
    }
    Invoke-Control $pin
    Wait-Favorites $true
    Write-Host 'PASS actual quick search Arabic match and explicit favorite pin'
    Invoke-Control (DialogButton @('Close','إغلاق'))
    Start-Sleep -Milliseconds 350
    Invoke-Control (Find-Id 'Ouzen.Toolbar.QuickSearch')
    Search 'windows startup'
    Select-Result $expected
    $pin=Find-Favorite
    if($pin.Current.Name -notin @('Remove from favorites','إزالة من المفضلة')){
        throw 'Saved favorite did not reopen with the correct unpin action'
    }
    Invoke-Control $pin
    Wait-Favorites $false
    Write-Host 'PASS actual English alias, reopened favorite and explicit unpin'
    Invoke-Control (DialogButton @('Open selected','فتح المحدد'))
    Start-Sleep -Milliseconds 700
    $settings=Find-Id 'Ouzen.Nav.settings'
    if([string]::IsNullOrWhiteSpace($settings.Current.ItemStatus)){
        throw 'Settings result did not navigate to the actual Settings view'
    }
    Write-Host 'PASS actual selected command navigated to Settings'
}
finally {
    if(!$hadFile -and (Test-Path -LiteralPath $fav) -and @(Read-Favorites).Count -eq 0){
        Remove-Item -LiteralPath $fav
    }
}
