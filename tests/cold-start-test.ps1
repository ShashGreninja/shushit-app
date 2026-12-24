# Can Settings be opened from closed, used, and closed again without being seen?
# Same target: microphone access for Snipping Tool, matched by exact app ID.
# Closes any open Settings window. Restores the permission; compares all apps before and after.
$ErrorActionPreference = 'Stop'
$cap    = 'microphone'
$family = 'Microsoft.ScreenSketch_8wekyb3d8bbwe'
$store  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore'
$log    = Join-Path $PSScriptRoot 'cold-start-result.txt'
Set-Content -Path $log -Value "Started $(Get-Date -Format s)" -Encoding utf8
function Write-Log($text) { Write-Host $text; Add-Content -Path $log -Value $text -Encoding utf8 }
function Read-Stored { (Get-Item "$store\$cap\$family").GetValue('Value') }
function Read-All {
    $all = @{}
    foreach ($c in Get-ChildItem $store) {
        foreach ($a in Get-ChildItem $c.PSPath) {
            if ($a.PSChildName -ne 'NonPackaged') { $all["$($c.PSChildName) / $($a.PSChildName)"] = "$($a.GetValue('Value'))" }
        }
    }
    $all
}

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -Path (Join-Path $PSScriptRoot 'SettingsWindow.cs')
$null = [Windows.Security.Authorization.AppCapabilityAccess.AppCapability, Windows.Security.Authorization.AppCapabilityAccess, ContentType = WindowsRuntime]
$null = [Windows.System.User, Windows.System, ContentType = WindowsRuntime]
$user = [Windows.System.User]::GetDefault()
$AE = [System.Windows.Automation.AutomationElement]

function Read-Windows {
    try { [Windows.Security.Authorization.AppCapabilityAccess.AppCapability]::CreateWithProcessIdForUser($user, $cap, [uint32]$id).CheckAccess() } catch { 'app closed' }
}
function Close-Settings {
    $h = [Win]::FindAnySettings()
    if ($h -ne [IntPtr]::Zero) { $null = [Win]::PostMessage($h, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) }
    foreach ($i in 1..40) { if ([Win]::FindAnySettings() -eq [IntPtr]::Zero) { return }; Start-Sleep -Milliseconds 200 }
    throw 'Settings did not close'
}
function Find-Toggle([scriptblock]$getFrame) {
    $c = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, "${family}_ToggleSwitch")
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt 15000) {
        $h = & $getFrame
        if ($h -ne [IntPtr]::Zero) {
            try { $e = $AE::FromHandle($h).FindFirst('Descendants', $c); if ($e) { return $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern) } } catch { }
        }
        Start-Sleep -Milliseconds 50
    }
    throw 'switch not found'
}
function Test-Round($label, [bool]$hide, [bool]$endProcess, $wanted, $expect) {
    Close-Settings; Start-Sleep -Seconds 1
    if ($endProcess) { Get-Process SystemSettings -ErrorAction Ignore | Stop-Process -Force -Confirm:$false; Start-Sleep -Seconds 1 }
    $asleep = [bool](Get-Process SystemSettings -ErrorAction Ignore)
    $null = [Win]::SetForegroundWindow($mine); Start-Sleep -Milliseconds 400
    $focusReady = [Win]::GetForegroundWindow() -eq $mine
    Write-Log "$label | Settings process already in background: $asleep"
    [Win]::StartWatch($hide, $mine)
    try {
        $sw = [Diagnostics.Stopwatch]::StartNew()
        Start-Process 'ms-settings:privacy-microphone'
        $t = Find-Toggle { [Win]::Frame }
        $found = $sw.ElapsedMilliseconds
        if ("$($t.Current.ToggleState)" -ne $wanted) { $t.Toggle() }
        while ($sw.ElapsedMilliseconds -lt 25000) { $st = Read-Windows; if ("$st" -like $expect) { break }; Start-Sleep -Milliseconds 20 }
        $done = $sw.ElapsedMilliseconds
        Start-Sleep -Milliseconds 1500
        Close-Settings
        Start-Sleep -Milliseconds 700
    } catch {
        Write-Log "   FAILED: $($_.Exception.Message) | $([Win]::Describe())"
        Write-Log "   Settings process running: $([bool](Get-Process SystemSettings -ErrorAction Ignore)) | visible $([Math]::Round([Win]::SeenMs)) ms | moved $([Win]::Moves) time(s)"
        return
    } finally { [Win]::StopWatch() }
    Write-Log ("   windows={0} | switch found after {1} ms, confirmed after {2} ms" -f $st, $found, $done)
    Write-Log ("   visible on screen {0:N0} ms | focus lost {1:N0} ms in total, longest {2:N0} ms (focus set up: {3}) | moved {4} time(s)" -f [Win]::SeenMs, [Win]::FocusMs, [Win]::FocusLongest, $focusReady, [Win]::Moves)
}

if (Get-Process SnippingTool -ErrorAction Ignore) { Write-Log 'ABORTED: Snipping Tool is already open'; return }
if ((Read-Stored) -ne 'Allow') { Write-Log 'ABORTED: expected Allow'; return }
$before = Read-All
$place = New-Object Win+PLACEMENT
$place.length = [Runtime.InteropServices.Marshal]::SizeOf([type][Win+PLACEMENT])
$open = [Win]::FindSettings()
$havePlace = $open -ne [IntPtr]::Zero
if ($havePlace) { $null = [Win]::GetWindowPlacement($open, [ref]$place) }
Write-Log "Settings open at start: $havePlace"
$id = $null
try {
    Start-Process "shell:AppsFolder\$family!App"
    foreach ($i in 1..40) {
        Start-Sleep -Milliseconds 250
        $p = Get-Process SnippingTool -ErrorAction Ignore | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
        if ($p) { $id = $p.Id; $mine = $p.MainWindowHandle; break }
    }
    if (-not $id) { throw 'Snipping Tool window did not appear' }
    Test-Round '1. opened normally'            $false $false 'Off' 'Denied*'
    foreach ($n in 2..7) {
        if ((Read-Stored) -eq 'Allow') { Test-Round "$n. hidden from closed" $true $false 'Off' 'Denied*' }
        else { Test-Round "$n. hidden from closed" $true $false 'On' 'Allowed' }
    }
}
catch { Write-Log "ERROR: $($_.Exception.Message)" }
finally {
    try {
        # Would the user's next normal opening of Settings appear in the right place?
        Close-Settings
        Start-Process 'ms-settings:privacy-microphone'; Start-Sleep -Seconds 4
        $h = [Win]::FindSettings(); $r = New-Object Win+RECT; $null = [Win]::GetWindowRect($h, [ref]$r)
        Write-Log "Next normal opening: on screen=$([Win]::OnScreen($h)) maximised=$([Win]::IsZoomed($h)) position=$($r.L),$($r.T),$($r.R),$($r.B)"
        if ((Read-Stored) -ne 'Allow') { (Find-Toggle { [Win]::FindSettings() }).Toggle(); Start-Sleep -Seconds 1; Write-Log 'Switched back on during cleanup' }
        if ($havePlace) { $null = [Win]::SetWindowPlacement($h, [ref]$place); Start-Sleep -Milliseconds 500 }
        Close-Settings
    } catch { Write-Log "CLEANUP PROBLEM: $($_.Exception.Message)" }
    Write-Log "End: stored=$(Read-Stored) windows=$(Read-Windows)"
    Get-Process SnippingTool -ErrorAction Ignore | Stop-Process -Confirm:$false
    $after = Read-All; $diff = 0
    foreach ($k in (@($before.Keys) + @($after.Keys) | Sort-Object -Unique)) { if ($before[$k] -ne $after[$k]) { $diff++; Write-Log "CHANGED $k : '$($before[$k])' -> '$($after[$k])'" } }
    Write-Log "Compared $($before.Count) stored permissions; $diff changed"
    Write-Log 'FINISHED'
}
