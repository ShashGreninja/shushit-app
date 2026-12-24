# Follow-up: can the off-screen Settings method avoid stealing keyboard focus?
# Snipping Tool's own window stands in for "the app the user is typing in".
# Compares: 1 nothing special, 2 marking Settings as "do not activate", 3 handing focus back.
$ErrorActionPreference = 'Stop'
$cap    = 'microphone'
$family = 'Microsoft.ScreenSketch_8wekyb3d8bbwe'
$key    = "HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\$cap\$family"
$log    = Join-Path $PSScriptRoot 'focus-result.txt'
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
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
  // Watches focus on its own thread, so time lost during an action is counted too
  static volatile bool run; static System.Threading.Thread th;
  public static double LostMs, LongestMs; public static int Times;
  public static void StartWatch(IntPtr mine, bool handBack) {
    LostMs = 0; LongestMs = 0; Times = 0; run = true;
    th = new System.Threading.Thread(delegate() {
      var sw = System.Diagnostics.Stopwatch.StartNew(); double start = -1;
      while (run) {
        bool ok = GetForegroundWindow() == mine; double t = sw.Elapsed.TotalMilliseconds;
        if (!ok) { if (start < 0) { start = t; Times++; } if (handBack) SetForegroundWindow(mine); }
        else if (start >= 0) { LostMs += t - start; LongestMs = Math.Max(LongestMs, t - start); start = -1; }
        System.Threading.Thread.Sleep(1);
      }
      if (start >= 0) { double d = sw.Elapsed.TotalMilliseconds - start; LostMs += d; LongestMs = Math.Max(LongestMs, d); }
    });
    th.Start();
  }
  public static void StopWatch() { run = false; th.Join(); }
}
'@
$null = [Windows.Security.Authorization.AppCapabilityAccess.AppCapability, Windows.Security.Authorization.AppCapabilityAccess, ContentType = WindowsRuntime]
$null = [Windows.System.User, Windows.System, ContentType = WindowsRuntime]
$user = [Windows.System.User]::GetDefault()
$AE = [System.Windows.Automation.AutomationElement]

$frame = $null
foreach ($w in $AE::RootElement.FindAll('Children', (New-Object System.Windows.Automation.PropertyCondition($AE::ClassNameProperty, 'ApplicationFrameWindow')))) {
    $core = $w.FindFirst('Children', (New-Object System.Windows.Automation.PropertyCondition($AE::ClassNameProperty, 'Windows.UI.Core.CoreWindow')))
    if ($core -and (Get-Process -Id $core.Current.ProcessId).ProcessName -eq 'SystemSettings') { $frame = [IntPtr]$w.Current.NativeWindowHandle }
}
function Read-Windows($id) {
    try { [Windows.Security.Authorization.AppCapabilityAccess.AppCapability]::CreateWithProcessIdForUser($user, $cap, [uint32]$id).CheckAccess() } catch { 'app closed' }
}
function Get-Toggle {
    $c = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, "${family}_ToggleSwitch")
    foreach ($i in 1..40) {
        $e = $AE::FromHandle($frame).FindFirst('Descendants', $c)
        if ($e) { return $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern) }
        Start-Sleep -Milliseconds 200
    }
    throw 'switch not found'
}
function Measure-Focus([scriptblock]$action, [bool]$handBack) {
    # Milliseconds in which the stand-in app did not have focus, over 2.5 seconds
    if ([Win]::GetForegroundWindow() -ne $mine) { $null = [Win]::SetForegroundWindow($mine); Start-Sleep -Milliseconds 400 }
    if ([Win]::GetForegroundWindow() -ne $mine) { & $action; Start-Sleep -Milliseconds 2500; return 'could not set up focus' }
    [Win]::StartWatch($mine, $handBack)
    try { & $action; Start-Sleep -Milliseconds 2500 } finally { [Win]::StopWatch() }
    'focus lost {0} time(s), {1:N0} ms in total, longest {2:N0} ms' -f [Win]::Times, [Win]::LostMs, [Win]::LongestMs
}
function Test-Round($label, $handBack) {
    Write-Log $label
    $t = Get-Toggle
    Write-Log "   switch off:  $(Measure-Focus { $t.Toggle() } $handBack) | windows=$(Read-Windows $id)"
    $t = Get-Toggle
    Write-Log "   switch on:   $(Measure-Focus { $t.Toggle() } $handBack) | windows=$(Read-Windows $id)"
    Write-Log "   change page: $(Measure-Focus { Start-Process 'ms-settings:privacy-webcam' } $handBack)"
    Write-Log "   and back:    $(Measure-Focus { Start-Process 'ms-settings:privacy-microphone' } $handBack)"
}

if (-not $frame) { Write-Log 'ABORTED: Settings is not open'; return }
if (Get-Process SnippingTool -ErrorAction Ignore) { Write-Log 'ABORTED: Snipping Tool is already open'; return }
if ((Read-Stored) -ne 'Allow') { Write-Log 'ABORTED: expected Allow'; return }

$place = New-Object Win+PLACEMENT
$place.length = [Runtime.InteropServices.Marshal]::SizeOf([type][Win+PLACEMENT])
$null = [Win]::GetWindowPlacement($frame, [ref]$place)
$style = [Win]::GetWindowLong($frame, -20)
$id = $null
try {
    Start-Process 'ms-settings:privacy-microphone'; Start-Sleep -Seconds 2
    $null = [Win]::ShowWindow($frame, 4)
    $null = [Win]::SetWindowPos($frame, [IntPtr]1, -4000, 100, 1200, 900, 0x10)
    Start-Process "shell:AppsFolder\$family!App"
    $mine = [IntPtr]::Zero
    foreach ($i in 1..40) {
        Start-Sleep -Milliseconds 250
        $p = Get-Process SnippingTool -ErrorAction Ignore | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
        if ($p) { $id = $p.Id; $mine = $p.MainWindowHandle; break }
    }
    if (-not $id) { throw 'Snipping Tool window did not appear' }
    Start-Sleep -Seconds 1
    Test-Round '1. nothing special' $false
    $null = [Win]::SetWindowLong($frame, -20, ($style -bor 0x08000000))
    Test-Round '2. Settings marked "do not activate"' $false
    $null = [Win]::SetWindowLong($frame, -20, $style)
    Test-Round '3. hand focus back at once' $true
}
catch { Write-Log "ERROR: $($_.Exception.Message)" }
finally {
    $null = [Win]::SetWindowLong($frame, -20, $style)
    $null = [Win]::SetWindowPlacement($frame, [ref]$place)
    Start-Process 'ms-settings:privacy-microphone'; Start-Sleep -Seconds 3
    if ((Read-Stored) -ne 'Allow') { try { (Get-Toggle).Toggle(); Start-Sleep -Seconds 1; Write-Log 'Switched back on during cleanup' } catch { Write-Log "RESTORE FAILED: $($_.Exception.Message)" } }
    Write-Log "End: stored=$(Read-Stored) windows=$(Read-Windows $id)"
    Get-Process SnippingTool -ErrorAction Ignore | Stop-Process -Confirm:$false
    Write-Log 'FINISHED'
}
