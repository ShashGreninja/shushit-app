# Reliability of hidden permission changes made only while the PC is idle, with retries.
# Each change starts with Settings closed, is confirmed by Windows, and is checked again after closing.
# Same target: microphone access for Snipping Tool. Restores it and compares all apps at the end.
param([int]$Changes = 100, [int]$IdleSeconds = 15, [int]$MaxAttempts = 4, [int]$MaxMinutes = 25)
$ErrorActionPreference = 'Stop'
$cap    = 'microphone'
$family = 'Microsoft.ScreenSketch_8wekyb3d8bbwe'
$store  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore'
$log    = Join-Path $PSScriptRoot 'idle-retry-result.txt'
Set-Content -Path $log -Value "Started $(Get-Date -Format s)" -Encoding utf8
function Write-Log($text) { Write-Host $text; Add-Content -Path $log -Value $text -Encoding utf8 }
function Read-Stored { (Get-Item "$store\$cap\$family").GetValue('Value') }
function Read-All {
    $all = @{}
    foreach ($c in Get-ChildItem $store) { foreach ($a in Get-ChildItem $c.PSPath) {
        if ($a.PSChildName -ne 'NonPackaged') { $all["$($c.PSChildName) / $($a.PSChildName)"] = "$($a.GetValue('Value'))" } } }
    $all
}
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -Path (Join-Path $PSScriptRoot 'SettingsWindow.cs')
[Win]::HandBack = $false
$null = [Windows.Security.Authorization.AppCapabilityAccess.AppCapability, Windows.Security.Authorization.AppCapabilityAccess, ContentType = WindowsRuntime]
$null = [Windows.System.User, Windows.System, ContentType = WindowsRuntime]
$user = [Windows.System.User]::GetDefault()
$AE = [System.Windows.Automation.AutomationElement]
$cond = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, "${family}_ToggleSwitch")

function Read-Windows {
    try { "$([Windows.Security.Authorization.AppCapabilityAccess.AppCapability]::CreateWithProcessIdForUser($user, $cap, [uint32]$id).CheckAccess())" } catch { 'app closed' }
}
function Find-Toggle($getFrame, $timeoutMs) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $timeoutMs) {
        $h = & $getFrame
        if ($h -ne [IntPtr]::Zero) {
            try { $e = $AE::FromHandle($h).FindFirst('Descendants', $cond); if ($e -and $e.Current.IsEnabled) { return $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern) } } catch { }
        }
        Start-Sleep -Milliseconds 50
    }
    throw 'switch not found'
}
function Close-Settings {
    # Asks the window to close; ends the process only if a failed attempt left it stuck
    $h = [Win]::FindAnySettings()
    if ($h -ne [IntPtr]::Zero) { $null = [Win]::PostMessage($h, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) }
    foreach ($i in 1..30) { if (-not (Get-Process SystemSettings -ErrorAction Ignore) -and [Win]::FindAnySettings() -eq [IntPtr]::Zero) { return $false }; Start-Sleep -Milliseconds 100 }
    Get-Process SystemSettings -ErrorAction Ignore | Stop-Process -Force -Confirm:$false
    Start-Sleep -Milliseconds 500
    $true
}
function Wait-Idle {
    # Waits for no input, and never touches a Settings window the user has open
    $waited = $false
    while ([Win]::IdleSeconds() -lt $IdleSeconds -or [Win]::FindSettings() -ne [IntPtr]::Zero) {
        if ($clock.Elapsed.TotalMinutes -gt $MaxMinutes) { return $null }
        $waited = $true; Start-Sleep -Milliseconds 500
    }
    $waited
}
function Invoke-Attempt($wanted, $expect) {
    $r = @{ ok = $false; why = ''; ms = 0; seen = 0 }
    [Win]::StartWatch($true, [Win]::GetForegroundWindow())
    try {
        $sw = [Diagnostics.Stopwatch]::StartNew()
        Start-Process 'ms-settings:privacy-microphone'
        $t = Find-Toggle { [Win]::Frame } 5000
        if ("$($t.Current.ToggleState)" -ne $wanted) { $t.Toggle() }
        while ($sw.ElapsedMilliseconds -lt 9000) { if ((Read-Windows) -like $expect) { $r.ok = $true; break }; Start-Sleep -Milliseconds 20 }
        if (-not $r.ok) { $r.why = 'not confirmed by Windows' }
        $r.ms = $sw.ElapsedMilliseconds
    } catch { $r.why = $_.Exception.Message }
    finally { $r.forced = Close-Settings; [Win]::StopWatch(); $r.seen = [Win]::SeenMs }
    if ($r.ok -and (Read-Windows) -notlike $expect) { $r.ok = $false; $r.why = 'reverted after closing' }
    $r
}

if (Get-Process SnippingTool -ErrorAction Ignore) { Write-Log 'ABORTED: Snipping Tool is already open'; return }
if ((Read-Stored) -ne 'Allow') { Write-Log 'ABORTED: expected Allow'; return }
$before = Read-All
$clock = [Diagnostics.Stopwatch]::StartNew()
$id = $null; $done = 0; $good = 0; $first = 0; $pauses = 0; $forced = 0; $seen = 0; $input = 0; $sameFocus = 0
$needed = @{}; $reasons = @{}; $times = New-Object Collections.Generic.List[double]
try {
    Start-Process "shell:AppsFolder\$family!App"
    foreach ($i in 1..40) { Start-Sleep -Milliseconds 250; $p = Get-Process SnippingTool -ErrorAction Ignore | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1; if ($p) { $id = $p.Id; $null = [Win]::ShowWindow($p.MainWindowHandle, 6); break } }
    if (-not $id) { throw 'Snipping Tool window did not appear' }
    foreach ($n in 1..$Changes) {
        if ((Read-Windows) -eq 'Allowed') { $wanted = 'Off'; $expect = 'Denied*' } else { $wanted = 'On'; $expect = 'Allowed' }
        $ok = $false; $stop = $false
        foreach ($a in 1..$MaxAttempts) {
            $w = Wait-Idle
            if ($null -eq $w) { $stop = $true; break }
            if ($w) { $pauses++ }
            $fg = [Win]::GetForegroundWindow(); $in = [Win]::LastInput()
            $r = Invoke-Attempt $wanted $expect
            Start-Sleep -Milliseconds 300
            if ([Win]::GetForegroundWindow() -eq $fg) { $sameFocus++ }
            if ([Win]::LastInput() -ne $in) { $input++ }
            if ($r.forced) { $forced++ }
            $seen = [Math]::Max($seen, $r.seen)
            if ($r.ok) { $ok = $true; $times.Add($r.ms); break }
            $reasons[$r.why] = 1 + $reasons[$r.why]
        }
        if ($stop) { Write-Log "Stopped early after $done changes: PC was in use"; break }
        $done++
        if ($ok) { $good++; if ($a -eq 1) { $first++ }; $needed[$a] = 1 + $needed[$a] } else { Write-Log "Change $n FAILED after $MaxAttempts attempts: $($r.why)" }
        if ($done % 10 -eq 0) { Write-Log "progress: $done done, $good confirmed, $first at first try ($([int]$clock.Elapsed.TotalSeconds) s)" }
    }
}
catch { Write-Log "ERROR: $($_.Exception.Message) at line $($_.InvocationInfo.ScriptLineNumber)" }
finally {
    $attempts = $times.Count + ($reasons.Values | Measure-Object -Sum).Sum
    Write-Log "RESULT: $good of $done changes confirmed by Windows; $first at the first try; $attempts attempts in all"
    Write-Log "Attempts needed: $(($needed.Keys | Sort-Object | ForEach-Object { "$($needed[$_]) took $_" }) -join ', ')"
    Write-Log "Failed attempts: $(($reasons.Keys | ForEach-Object { "$($reasons[$_]) x $_" }) -join '; ')"
    if ($times.Count) { $s = $times | Sort-Object; Write-Log "Time per successful attempt: median $($s[[int][Math]::Floor($s.Count / 2)]) ms, slowest $($s[-1]) ms" }
    Write-Log "Longest visible on screen: $([Math]::Round($seen)) ms | focus back on the same window afterwards: $sameFocus of $attempts | user input during an attempt: $input | pauses for user: $pauses | Settings had to be force-closed: $forced"
    try {
        if ((Read-Stored) -ne 'Allow') {
            Start-Process 'ms-settings:privacy-microphone'
            $t = Find-Toggle { [Win]::FindSettings() } 15000; if ("$($t.Current.ToggleState)" -ne 'On') { $t.Toggle() }; Start-Sleep -Seconds 1
            $null = Close-Settings; Write-Log 'Switched back on during cleanup'
        }
        Start-Process 'ms-settings:privacy-microphone'; Start-Sleep -Seconds 4
        $h = [Win]::FindSettings(); Write-Log "Next normal opening: on screen=$([Win]::OnScreen($h)) maximised=$([Win]::IsZoomed($h))"
        $null = Close-Settings
    } catch { Write-Log "CLEANUP PROBLEM: $($_.Exception.Message)" }
    Write-Log "End: stored=$(Read-Stored) windows=$(Read-Windows)"
    Get-Process SnippingTool -ErrorAction Ignore | Stop-Process -Confirm:$false
    $after = Read-All; $diff = 0
    foreach ($k in (@($before.Keys) + @($after.Keys) | Sort-Object -Unique)) { if ($before[$k] -ne $after[$k]) { $diff++; Write-Log "CHANGED $k : '$($before[$k])' -> '$($after[$k])'" } }
    Write-Log "Compared $($before.Count) stored permissions; $diff changed"
    Write-Log 'FINISHED'
}
