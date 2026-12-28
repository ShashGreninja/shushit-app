# Starts the app as a new person would, with no settings at all, and checks that it waits to be told before it scans.
#   .\app\tests\first-run.ps1 .\bin\Shushit.exe     takes about a minute. Reads the permissions, changes none
param($exe)
if (Get-Process SystemSettings -ErrorAction SilentlyContinue) { 'Windows Settings is open, and the first scan would close it, so nothing was tried'; exit }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]
$d = Join-Path $env:TEMP "shushit-first-$([guid]::NewGuid().ToString('N'))"; $null = New-Item -ItemType Directory $d
$script:p = $null; $script:w = $null
function Start-It([string[]]$more) { $script:w = $null; $script:p = Start-Process $exe -ArgumentList (@('--settings', "`"$d\settings.txt`"") + @($more | Where-Object { $_ })) -PassThru }
function Get-One($id, $seconds = 0) {
    $until = (Get-Date).AddSeconds($seconds)
    do {
        if (-not $script:w) { $script:w = $A::RootElement.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, $script:p.Id)) }
        if ($script:w) { $e = $script:w.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition $A::AutomationIdProperty, $id)); if ($e) { return $e } }
        Start-Sleep -Milliseconds 150
    } while ((Get-Date) -lt $until)
}
function Stop-It { if ($script:p -and -not $script:p.HasExited) { $null = $script:p.CloseMainWindow(); if (-not $script:p.WaitForExit(3000)) { Stop-Process -Id $script:p.Id } } }
try {
    Start-It
    $title = Get-One 'EmptyTitle' 15; if (-not $title) { throw 'no welcome' }
    "it says: $($title.Current.Name)"
    Start-Sleep 5
    "waits to be told: $(-not (Get-One 'ScanProgress') -and -not (Get-Process SystemSettings -ErrorAction SilentlyContinue))"
    "only one scan button: $((Get-One 'Scan').Current.IsOffscreen)"
    (Get-One 'CloseAndScan').GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    "scans once told: $([bool](Get-One 'MicrophoneCount' 45))"
    Stop-It
    "remembered: $((Test-Path "$d\settings.txt") -and -not (Select-String "$d\settings.txt" -Pattern 'started=False'))"
    Start-It
    "scans by itself the next time: $([bool](Get-One 'MicrophoneCount' 45))"
    Stop-It
    # Something that isn't an app. Nothing may be switched off for it
    'hello' | Set-Content "$d\notes.txt"
    Start-It '--shush', "`"$d\notes.txt`""
    "asked to open a text file in Shush mode: $((Get-One 'ShushText' 15).Current.Name)"
    "Shush mode stayed off: $(-not (Test-Path "$d\shush.txt"))"
}
catch { "STOPPED: $_" }
finally {
    if (Test-Path "$d\problems.txt") { Get-Content "$d\problems.txt" }
    Stop-It
    Remove-Item $d -Recurse
}
