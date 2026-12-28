# Presses the app's own buttons: switches Snipping Tool's microphone off, then "Put it all back". Changes nothing else.
#   .\app\tests\journey.ps1 .\bin\Shushit.exe     takes about two minutes, and the PC has to stay unlocked
#   .\app\tests\journey.ps1 .\bin\Shushit.exe -KeepOff     tries "Keep things off" instead: nobody may touch the PC for about four minutes
param($exe, [switch]$KeepOff)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]; $S = [Windows.Automation.TreeScope]::Descendants
$k = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore'
$mine = "$k\microphone\Microsoft.ScreenSketch_8wekyb3d8bbwe"
function Get-Mine { (Get-ItemProperty $mine).Value }
function Get-All { foreach ($c in Get-ChildItem $k) { foreach ($a in Get-ChildItem $c.PSPath) { $v = (Get-ItemProperty $a.PSPath -Name Value -ErrorAction Ignore).Value; if ($v) { "$($c.PSChildName)/$($a.PSChildName)=$v" } } } }
if ((Get-Mine) -ne 'Allow') { "starts as $(Get-Mine), so nothing was tried"; exit }
$before = Get-All
$d = Join-Path $env:TEMP "shushit-journey-$([guid]::NewGuid().ToString('N'))"; $null = New-Item -ItemType Directory $d
"version=2`r`nintroduced=True`r`nscanOnOpen=True" | Set-Content "$d\settings.txt" -Encoding Ascii
if ($KeepOff) {
    # As if it had been switched off yesterday, and something turned it back on
    "version=2`r`nintroduced=True`r`nscanOnOpen=False`r`nwatch=True`r`nkeepOff=True" | Set-Content "$d\settings.txt" -Encoding Ascii
    "$((Get-Date).AddDays(-1).ToString('s'))|Off|Microphone|Microphone|Microsoft.ScreenSketch_8wekyb3d8bbwe|Snipping Tool|Test." | Set-Content "$d\changes.txt" -Encoding Ascii
}
$p = Start-Process $exe -ArgumentList (@('--settings', "`"$d\settings.txt`"") + $(if ($KeepOff) { '--watch' })) -PassThru
$script:win = $null
function Find-Id($id, $seconds = 5) {
    $until = (Get-Date).AddSeconds($seconds)
    do {
        if (-not $script:win) { $script:win = $A::RootElement.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, $p.Id)) }
        if ($script:win) { $e = $script:win.FindFirst($S, (New-Object Windows.Automation.PropertyCondition $A::AutomationIdProperty, $id)); if ($e -and $e.Current.IsEnabled) { return $e } }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $until)
    throw "never saw $id"
}
function Push($id, $seconds = 5) {
    $e = Find-Id $id $seconds; $q = $null
    foreach ($t in [Windows.Automation.InvokePattern], [Windows.Automation.SelectionItemPattern], [Windows.Automation.ExpandCollapsePattern], [Windows.Automation.TogglePattern]) {
        if ($e.TryGetCurrentPattern($t::Pattern, [ref]$q)) { if ($q.Invoke) { $q.Invoke() } elseif ($q.Select) { $q.Select() } elseif ($q.Expand) { $q.Expand() } else { $q.Toggle() }; return }
    }
    throw "can't press $id"
}
try {
    # The Scan button is only enabled again once a scan is over
    $clock = [Diagnostics.Stopwatch]::StartNew()
    if ($KeepOff) {
        $until = (Get-Date).AddSeconds(330); while ((Get-Mine) -eq 'Allow' -and (Get-Date) -lt $until) { Start-Sleep 1 }
        "Keep things off: $(Get-Mine), $([int]$clock.Elapsed.TotalSeconds) s"
        if ((Get-Mine) -eq 'Allow') { throw 'it never switched off. Was somebody using the PC?' }
        Start-Sleep 25; "remembered: $((Get-Content "$d\changes.txt") -match 'again$' -ne $null)"
        # Opening Shushit again brings its window up
        Start-Process $exe -ArgumentList '--settings', "`"$d\settings.txt`"" -Wait
        $null = Find-Id 'Scan' 40
    }
    else {
    $null = Find-Id 'MicrophoneCount' 40; "scanned after $([int]$clock.Elapsed.TotalSeconds) s"
    Push 'NavApps'; Start-Sleep 1
    # It's among the unused apps if nobody recorded anything this week
    try { Push 'UnusedApps' 2; Start-Sleep 1 } catch { }
    Push 'AppSnipping Tool'; Start-Sleep 1
    Push 'SwitchOffMicrophone'
    $until = (Get-Date).AddSeconds(45); while ((Get-Mine) -eq 'Allow' -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 300 }
    "after Switch off: $(Get-Mine), $([int]$clock.Elapsed.TotalSeconds) s"
    # The button is only enabled again once the app has checked its work
    $null = Find-Id 'Scan' 40; Push 'NavAccess'; Start-Sleep 1
    $said = Find-Id 'AccessSummary' 10; "the app says: $($said.Current.Name)"
    }
    Push 'NavSettings'; Start-Sleep 1
    Push 'Reset'; Push 'PutBackAll'; Push 'PutBackSure'
    $until = (Get-Date).AddSeconds(60); while ((Get-Mine) -ne 'Allow' -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 300 }
    "after Put it all back: $(Get-Mine), $([int]$clock.Elapsed.TotalSeconds) s"
    $null = Find-Id 'Scan' 40; Start-Sleep 1
    $said = Find-Id 'AccessSummary' 30; "the app says: $($said.Current.Name)"
}
catch { "STOPPED: $_" }
finally {
    if ((Get-Mine) -ne 'Allow') { "NOT RESTORED YET, trying Undo all"; try {
        if ($p.HasExited) {
            "the app had stopped by itself, exit code $($p.ExitCode)"
            "version=2`r`nintroduced=True`r`nscanOnOpen=True" | Set-Content "$d\settings.txt" -Encoding Ascii
            $script:win = $null; $p = Start-Process $exe -ArgumentList '--settings', "`"$d\settings.txt`"" -PassThru; Start-Sleep 2; $null = Find-Id 'Scan' 40
        }
        Push 'NavAccess'; Push 'UndoAll' 30; Start-Sleep 25 } catch { "undo: $_" } }
    "Snipping Tool's microphone: $(Get-Mine)"
    $diff = Compare-Object $before (Get-All); if ($diff) { $diff | ForEach-Object { "CHANGED $($_.SideIndicator) $($_.InputObject)" } } else { 'every stored permission is as it was' }
    Get-Content "$d\changes.txt" -ErrorAction SilentlyContinue
    if (-not $p.HasExited) { $null = $p.CloseMainWindow(); if (-not $p.WaitForExit(3000)) { Stop-Process -Id $p.Id } }
    Remove-Item $d -Recurse
}
