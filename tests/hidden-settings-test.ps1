# Can the Settings-page method work while the Settings window is out of sight?
# Same target as before: microphone access for Snipping Tool, matched by exact app ID.
# Needs a Settings window to be open already. Restores the permission and the window.
$ErrorActionPreference = 'Stop'
$cap    = 'microphone'
$family = 'Microsoft.ScreenSketch_8wekyb3d8bbwe'
$key    = "HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\$cap\$family"
$log    = Join-Path $PSScriptRoot 'hidden-settings-result.txt'
Set-Content -Path $log -Value "Started $(Get-Date -Format s)" -Encoding utf8
function Write-Log($text) { Write-Host $text; Add-Content -Path $log -Value $text -Encoding utf8 }
function Read-Stored { (Get-Item $key).GetValue('Value') }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Win {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct PLACEMENT { public int length, flags, showCmd, minX, minY, maxX, maxY; public RECT normal; }
  [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr h, ref PLACEMENT p);
  [DllImport("user32.dll")] public static extern bool SetWindowPlacement(IntPtr h, ref PLACEMENT p);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
}
'@
$null = [Windows.Security.Authorization.AppCapabilityAccess.AppCapability, Windows.Security.Authorization.AppCapabilityAccess, ContentType = WindowsRuntime]
$null = [Windows.System.User, Windows.System, ContentType = WindowsRuntime]
$user = [Windows.System.User]::GetDefault()

$AE   = [System.Windows.Automation.AutomationElement]
$frame = $null
foreach ($w in $AE::RootElement.FindAll('Children', (New-Object System.Windows.Automation.PropertyCondition($AE::ClassNameProperty, 'ApplicationFrameWindow')))) {
    $core = $w.FindFirst('Children', (New-Object System.Windows.Automation.PropertyCondition($AE::ClassNameProperty, 'Windows.UI.Core.CoreWindow')))
    if ($core -and (Get-Process -Id $core.Current.ProcessId).ProcessName -eq 'SystemSettings') { $frame = [IntPtr]$w.Current.NativeWindowHandle }
}

function Read-Windows($id) {
    try { [Windows.Security.Authorization.AppCapabilityAccess.AppCapability]::CreateWithProcessIdForUser($user, $cap, [uint32]$id).CheckAccess() }
    catch { 'app closed' }
}
function Test-OnScreen {
    if ([Win]::IsIconic($frame)) { return $false }
    $r = New-Object Win+RECT; $null = [Win]::GetWindowRect($frame, [ref]$r)
    ($r.R -gt 0) -and ($r.B -gt 0) -and ($r.L -lt 1920) -and ($r.T -lt 1080)
}
function Get-Toggle([int]$timeoutMs = 8000) {
    $c = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, "${family}_ToggleSwitch")
    $sw = [Diagnostics.Stopwatch]::StartNew()
    do {
        $e = $AE::FromHandle($frame).FindFirst('Descendants', $c)
        if ($e) { return $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern) }
        Start-Sleep -Milliseconds 200
    } while ($sw.ElapsedMilliseconds -lt $timeoutMs)
    throw 'switch not found'
}
function Set-Permission($wanted, $expect) {
    try {
        $t = Get-Toggle
        if ("$($t.Current.ToggleState)" -ne $wanted) { $t.Toggle() }
        $sw = [Diagnostics.Stopwatch]::StartNew()
        do { $st = Read-Windows $id; if ("$st" -like $expect) { break }; Start-Sleep -Milliseconds 50 } while ($sw.ElapsedMilliseconds -lt 10000)
        "stored=$(Read-Stored) windows=$st after=$($sw.ElapsedMilliseconds)ms"
    } catch { "FAILED: $($_.Exception.Message)" }
}
function Open-Page($page) {
    # Reports how long Settings was visible or held focus in the 3 seconds after switching page
    $vis = 0; $foc = 0; $n = 0
    Start-Process "ms-settings:$page"
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt 3000) {
        $n++
        if (Test-OnScreen) { $vis++ }
        if ([Win]::GetForegroundWindow() -eq $frame) { $foc++ }
        Start-Sleep -Milliseconds 15
    }
    "visible {0:P0} of the time, had focus {1:P0} of the time" -f ($vis / $n), ($foc / $n)
}
function Hide-Minimised { $null = [Win]::ShowWindow($frame, 6); Start-Sleep -Milliseconds 1500 }
function Hide-OffScreen {
    $null = [Win]::ShowWindow($frame, 4)                                        # normal size, no focus
    $null = [Win]::SetWindowPos($frame, [IntPtr]1, -4000, 100, 1200, 900, 0x10)  # to the back, off-screen, no focus
    Start-Sleep -Milliseconds 1500
}
function Test-Mode($label) {
    $before = [Win]::GetForegroundWindow()
    Write-Log "$label | on screen: $(Test-OnScreen)"
    Write-Log "   switch off: $(Set-Permission 'Off' 'Denied*')"
    Write-Log "   switch on:  $(Set-Permission 'On' 'Allowed')"
    Write-Log "   still hidden: $(-not (Test-OnScreen))  focus unchanged: $([Win]::GetForegroundWindow() -eq $before)"
}

if (-not $frame) { Write-Log 'ABORTED: Settings is not open'; return }
if (Get-Process SnippingTool -ErrorAction Ignore) { Write-Log 'ABORTED: Snipping Tool is already open'; return }
if ((Read-Stored) -ne 'Allow') { Write-Log 'ABORTED: expected Allow'; return }

$place = New-Object Win+PLACEMENT
$place.length = [Runtime.InteropServices.Marshal]::SizeOf([type][Win+PLACEMENT])
$null = [Win]::GetWindowPlacement($frame, [ref]$place)
$id = $null
try {
    Start-Process "shell:AppsFolder\$family!App"
    foreach ($i in 1..40) { Start-Sleep -Milliseconds 250; $p = Get-Process SnippingTool -ErrorAction Ignore | Select-Object -First 1; if ($p) { $id = $p.Id; break } }
    if (-not $id) { throw 'Snipping Tool did not start' }
    Start-Process 'ms-settings:privacy-microphone'; Start-Sleep -Seconds 3
    Write-Log "Baseline: stored=$(Read-Stored) windows=$(Read-Windows $id)"

    Hide-Minimised;  Test-Mode 'A. minimised'
    Hide-OffScreen;  Test-Mode 'B. off-screen'

    Hide-OffScreen
    Write-Log "C. off-screen, then switch page: $(Open-Page 'privacy-webcam')"
    Write-Log "   and back to microphone:       $(Open-Page 'privacy-microphone')"
    Test-Mode '   toggle after switching page'

    Hide-Minimised
    Write-Log "D. minimised, then switch page:  $(Open-Page 'privacy-webcam')"
}
catch { Write-Log "ERROR: $($_.Exception.Message)" }
finally {
    $null = [Win]::SetWindowPlacement($frame, [ref]$place)
    Start-Process 'ms-settings:privacy-microphone'; Start-Sleep -Seconds 3
    if ((Read-Stored) -ne 'Allow' -or "$(Read-Windows $id)" -ne 'Allowed') { Write-Log "Restoring visibly: $(Set-Permission 'On' 'Allowed')" }
    Write-Log "End: stored=$(Read-Stored) windows=$(Read-Windows $id)"
    if ($id) { Stop-Process -Id $id -Confirm:$false -ErrorAction Ignore }
    Write-Log 'FINISHED'
}
