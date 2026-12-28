# Presses the app's own Shush mode buttons: on, checks that a desktop program is really refused, off. The mic, camera and location are off for about ten seconds.
#   .\app\tests\shush.ps1 .\bin\Shushit.exe     takes about a minute, and the PC has to stay unlocked
#   .\app\tests\shush.ps1 .\bin\Shushit.exe -Restart     stops the app while Shush mode is on, starts it the way Windows would, and lets it end by itself
#   .\app\tests\shush.ps1 .\bin\Shushit.exe -App Probe     until that app closes, for one in the list of recent apps. It is started, and a minute after it's gone everything comes back
#   .\app\tests\shush.ps1 .\bin\Shushit.exe -Scan     scans while it's on, and presses Turn off in the middle of that
#   .\app\tests\shush.ps1 .\bin\Shushit.exe -PutBack     ends it with "Put it all back"
#   .\app\tests\shush.ps1 .\bin\Shushit.exe -Outside     turns it on the way the Start menu does, without a window
# Starts nothing unless all three are on, nothing uses the mic or camera, and Windows Settings is closed. Presses only the shared switches.
param($exe, [switch]$Restart, [string]$App, [switch]$Scan, [switch]$PutBack, [switch]$Outside)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Device
# Asks for each one and says only whether Windows allows it. No sound, picture or place is ever read.
Add-Type -ReferencedAssemblies System.Device @'
using System; using System.Device.Location; using System.Runtime.InteropServices;
public static class Ask {
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Wave { public ushort Tag, Channels; public uint Rate, Bytes; public ushort Align, Bits, Extra; }
    [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, uint device, ref Wave f, IntPtr call, IntPtr me, uint flags);
    [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);
    public static string Mic() { IntPtr h; var f = new Wave { Tag = 1, Channels = 1, Rate = 44100, Bytes = 88200, Align = 2, Bits = 16 }; if (waveInOpen(out h, 0xFFFFFFFF, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) return "denied"; waveInClose(h); return "allowed"; }
    [DllImport("mfplat.dll")] static extern int MFStartup(uint v, uint f);
    [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out IntPtr a, uint n);
    [DllImport("mf.dll")] static extern int MFEnumDeviceSources(IntPtr a, out IntPtr list, out uint n);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Two(IntPtr me, ref Guid a, ref Guid b);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Make(IntPtr me, ref Guid a, out IntPtr b);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int None(IntPtr me);
    static T Slot<T>(IntPtr o, int n) { return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), n * IntPtr.Size), typeof(T)); }
    public static string Camera() {
        IntPtr want, list, source; uint n; MFStartup(0x20070, 0); MFCreateAttributes(out want, 1);
        Guid key = new Guid("c60ac5fe-252a-478f-a0ef-bc8fa5f7cad3"), camera = new Guid("8ac3587a-4ae7-42d8-99e0-0a6013eef90f"), id = new Guid("279a808d-aec7-40c8-9c6b-a6b492c78a66");
        Slot<Two>(want, 24)(want, ref key, ref camera);
        if (MFEnumDeviceSources(want, out list, out n) != 0 || n == 0) return "no camera";
        int hr = Slot<Make>(Marshal.ReadIntPtr(list), 33)(Marshal.ReadIntPtr(list), ref id, out source);
        if (hr == 0) { Slot<None>(source, 12)(source); Marshal.Release(source); }
        return hr == 0 ? "allowed" : hr == unchecked((int)0x80070005) ? "denied" : "failed 0x" + hr.ToString("X8"); }
    public static string Location() { using (var w = new GeoCoordinateWatcher()) { w.TryStart(true, TimeSpan.FromSeconds(3)); return w.Permission == GeoPositionPermission.Denied ? "denied" : w.Permission == GeoPositionPermission.Granted ? "allowed" : "unknown"; } }
    public static string All() { return "mic " + Mic() + ", camera " + Camera() + ", location " + Location(); }
}
'@
$A = [Windows.Automation.AutomationElement]; $S = [Windows.Automation.TreeScope]::Descendants
$store = 'Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore'
$once = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\RunOnce'
function Get-Three { (@('microphone', 'webcam', 'location') | ForEach-Object { (Get-ItemProperty "HKCU:\$store\$_").Value }) -join ' ' }
function Get-Saved { foreach ($r in 'HKCU', 'HKLM') { foreach ($k in Get-ChildItem "${r}:\$store" -Recurse -ErrorAction SilentlyContinue) { $v = $k.GetValue('Value'); if ($v) { "$($k.Name)=$v" } } } }
function Get-Once { (Get-ItemProperty $once -ErrorAction Ignore).'Shushit Shush mode' }
function Test-Until($what, $seconds) { $until = (Get-Date).AddSeconds($seconds); while (-not (& $what)) { if ((Get-Date) -gt $until) { return $false }; Start-Sleep -Milliseconds 200 }; $true }
$On = 'Allow Allow Allow'; $Off = 'Deny Deny Deny'
if ((Get-Three) -ne $On) { "starts as $(Get-Three), so nothing was tried"; exit }
if ($PutBack -and (Get-ItemProperty ($once -replace 'Once$') -ErrorAction Ignore).Shushit) { 'Shushit starts with Windows here, and this would turn that off, so nothing was tried'; exit }
if (Get-Once) { 'Shush mode is on in another copy, so nothing was tried'; exit }
$before = Get-Saved
"before: $([Ask]::All())"
$d = Join-Path $env:TEMP "shushit-shush-$([guid]::NewGuid().ToString('N'))"; $null = New-Item -ItemType Directory $d
# With this setting it never closes a Settings window that someone is using
"version=2`r`nintroduced=True`r`nscanOnOpen=True`r`ncloseWindowsSettings=False" | Set-Content "$d\settings.txt" -Encoding Ascii
$p = Start-Process $exe -ArgumentList (@('--settings', "`"$d\settings.txt`"") + @(if ($Outside) { '--shush' })) -PassThru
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
    if ($e.TryGetCurrentPattern([Windows.Automation.InvokePattern]::Pattern, [ref]$q)) { $q.Invoke() }
    elseif ($e.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern, [ref]$q)) { $q.Select() }
    else { throw "can't press $id" }
}
$clock = [Diagnostics.Stopwatch]::StartNew()
function Say($text) { "{0,5:0.0} s  {1}" -f $clock.Elapsed.TotalSeconds, $text }
try {
    if ($Outside) {
        # A question would bring the window up. That's a no.
        if (-not (Test-Until { (Get-Three) -eq $Off -or $script:p.MainWindowHandle -ne 0 -or $script:p.Refresh() } 60) -or (Get-Three) -ne $Off) { throw "only got to $(Get-Three)" }
        Say "all three are off, and no window came up: $($p.Refresh(); $p.MainWindowHandle -eq 0)"
        Start-Sleep 3
        Say "a desktop program: $([Ask]::All())"
        # Asking twice only brings the window back
        Start-Process $exe -ArgumentList '--settings', "`"$d\settings.txt`"", '--shush' -Wait
        Push 'ShushOff' 10
        if (-not (Test-Until { (Get-Three) -eq $On } 60)) { throw "still $(Get-Three)" }
        Say "turned off from its window: $((Find-Id 'ShushOn' 20).Current.Name)"
        return
    }
    # The card appears once the first scan is over
    $null = Find-Id 'ShushOn' 45
    # Choosing it isn't a click, so the list opens with the first press of Turn on
    if ($App) { Push 'ShushEndApp'; Push 'ShushOn'; Push "ShushPick$App"; Start-Sleep -Milliseconds 500 }
    Push 'ShushOn'
    Say 'pressed Turn on'
    # A question comes up when something uses the mic or camera, or Settings is open. That's a no.
    $until = (Get-Date).AddSeconds(60)
    while ((Get-Three) -ne $Off) {
        $q = $script:win.FindFirst($S, (New-Object Windows.Automation.PropertyCondition $A::AutomationIdProperty, 'ShushNo'))
        if ($q) { $said = (Find-Id 'ShushText').Current.Name; Push 'ShushNo'; throw "it asked first: $said" }
        if ((Get-Date) -gt $until) { throw "only got to $(Get-Three)" }
        Start-Sleep -Milliseconds 200
    }
    $null = Find-Id 'ShushOff' 20
    Say "the app says: $((Find-Id 'ShushText').Current.Name) $((Find-Id 'ShushUnder').Current.Name)"
    Say "a desktop program: $([Ask]::All())"
    if ($Restart) {
        Stop-Process -Id $p.Id; $p.WaitForExit()
        Say 'stopped the app, as in a crash'
        # As if it was set to one hour, two hours ago
        (Get-Content "$d\shush.txt") -replace '^end=.*', "end=Hour`r`nuntil=$((Get-Date).ToUniversalTime().AddHours(-1).ToString('s'))" | Set-Content "$d\shush.txt" -Encoding Ascii
        $line = Get-Once; Say "Windows would start: $line"
        # Windows takes the line away before it starts the program
        Remove-ItemProperty $once 'Shushit Shush mode'
        $p = Start-Process ($line -replace '^"([^"]+)".*', '$1') -ArgumentList ($line -replace '^"[^"]+" ', '') -PassThru
        if (-not (Test-Until { (Get-Three) -eq $On } 60)) { throw "still $(Get-Three)" }
        Say 'everything is back on, without a press'
        Say "it closed itself afterwards: $($p.WaitForExit(25000))"
    }
    elseif ($App) {
        if (-not (Test-Until { (Get-Three) -eq $On } 150)) { throw "still $(Get-Three)" }
        $null = Find-Id 'ShushOn' 20
        Say "the app says: $((Find-Id 'ShushText').Current.Name)"
    }
    elseif ($Scan) {
        Push 'Scan'; Start-Sleep 1; Push 'ShushOff'; Start-Sleep 1
        Say "during a scan: $((Find-Id 'ShushUnder').Current.Name)"
        if (-not (Test-Until { (Get-Three) -eq $On } 60)) { throw "still $(Get-Three)" }
        $null = Find-Id 'ShushOn' 20
        Say "the app says: $((Find-Id 'ShushText').Current.Name) $((Find-Id 'MicrophoneTotal').Current.Name)"
    }
    elseif ($PutBack) {
        Push 'NavSettings'; Start-Sleep 1; Push 'PutBackAll'; Push 'PutBackSure'
        if (-not (Test-Until { (Get-Three) -eq $On } 60)) { throw "still $(Get-Three)" }
        Say 'everything is back on'
    }
    else {
        # Closing the window keeps the app by the clock. Opening it again brings the window back.
        $null = $p.CloseMainWindow(); Start-Sleep 1
        Say "still running after closing its window: $(-not $p.HasExited)"
        Start-Process $exe -ArgumentList '--settings', "`"$d\settings.txt`"" -Wait
        $script:win = $null
        Push 'ShushOff' 10
        if (-not (Test-Until { (Get-Three) -eq $On } 60)) { throw "still $(Get-Three)" }
        $null = Find-Id 'ShushOn' 20
        Say "the app says: $((Find-Id 'ShushText').Current.Name)"
    }
}
catch { "STOPPED: $_" }
finally {
    if ((Get-Three) -ne $On) {
        "NOT RESTORED YET ($(Get-Three)), trying again"
        try {
            if ($p.HasExited) { $script:win = $null; $p = Start-Process $exe -ArgumentList '--settings', "`"$d\settings.txt`"" -PassThru }
            Push 'ShushOff' 60; $null = Test-Until { (Get-Three) -eq $On } 60
        } catch { "again: $_" }
        if ((Get-Three) -ne $On) { 'STILL NOT RESTORED. Turn on the first switch on the microphone, camera and location pages of Windows Settings.' }
    }
    "after: $([Ask]::All())"
    $diff = Compare-Object $before @(Get-Saved); if ($diff) { $diff | ForEach-Object { "CHANGED $($_.SideIndicator) $($_.InputObject)" } } else { "all $($before.Count) stored permissions are as they were" }
    "left behind: $(@(Get-ChildItem $d -Filter 'shush*').Count) files, start-up line: $([bool](Get-Once))"
    if (Test-Path "$d\problems.txt") { Get-Content "$d\problems.txt" }
    if (-not $p.HasExited) { $null = $p.CloseMainWindow(); if (-not $p.WaitForExit(3000)) { Stop-Process -Id $p.Id } }
    if ((Get-Three) -eq $On) { Remove-Item $d -Recurse }
}
