# Uninstalls while the undo list names something nobody can read any more. It has to say so before it removes anything.
#   .\installer\tests\setup-still-off.ps1 .\bin\ShushitSetup.exe     scans once, presses no switch
# Not at the same time as setup.ps1: they use the same places in the registry.
#   -Gone     the app on that list was removed instead, so there is nothing to wait for
param($setup, [switch]$Gone)
if (Get-Process SystemSettings -ErrorAction SilentlyContinue) { 'Windows Settings is open'; exit }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]
$d = Join-Path $env:TEMP "shushit still $([guid]::NewGuid().ToString('N'))"; $null = New-Item -ItemType Directory "$d\data"
"version=2`r`nintroduced=True`r`nscanOnOpen=True" | Set-Content "$d\data\settings.txt" -Encoding Ascii
"2026-12-27T21:00:00|Off|Microphone|$(if ($Gone) { 'Microphone' } else { 'Nowhere' })|Made.UpApp_8wekyb3d8bbwe|Made Up|Test" | Set-Content "$d\data\changes.txt" -Encoding Ascii
function One($id, $what, $s = 20) { $u = (Get-Date).AddSeconds($s); do { $w = $A::RootElement.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, $id)); if ($w) { $e = $w.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition $A::AutomationIdProperty, $what)); if ($e) { return $e } }; Start-Sleep -Milliseconds 150 } while ((Get-Date) -lt $u); throw "never saw $what" }
function Push($id, $what) { (One $id $what).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Title($id, $t, $s = 40) { $u = (Get-Date).AddSeconds($s); do { $n = (One $id 'SetupTitle').Current.Name; if ($n -eq $t) { return "ok    $t" }; Start-Sleep -Milliseconds 200 } while ((Get-Date) -lt $u); "FAIL  wanted '$t', it says '$n'" }
$p = $null
try {
    $i = Start-Process $setup -ArgumentList '--test', "`"$d`"", '--silent' -PassThru; $null = $i.WaitForExit(20000); "installed: $($i.ExitCode)"
    $p = Start-Process "$d\app\Uninstall.exe" -ArgumentList '--test', "`"$d`"" -PassThru
    Push $p.Id 'Go'; Start-Sleep 2
    if ($Gone) { Title $p.Id 'Shushit is gone'; Push $p.Id 'Go'; $null = $p.WaitForExit(4000); Start-Sleep 4; "folder gone: $(-not (Test-Path "$d\app"))"; Get-Content "$d\data\changes.txt"; return }
    $app = Get-Process Shushit | Where-Object { $_.Path -eq "$d\app\Shushit.exe" }
    "the app shows itself: $([bool]$app)"
    $until = (Get-Date).AddSeconds(35)
    do { Start-Sleep -Milliseconds 300; $w = $A::RootElement.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, $app.Id)); $said = if ($w) { $w.FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -like "Windows didn't show*" } | Select-Object -First 1 } } while (-not $said.Current.Name -and (Get-Date) -lt $until)
    "it says: $($said.Current.Name)"
    $null = $app.CloseMainWindow(); Title $p.Id 'Some access is still off'
    "nothing removed yet: $(Test-Path "$d\app\Shushit.exe")"
    Push $p.Id 'Go'; Title $p.Id 'Shushit is gone'
    Push $p.Id 'Go'; $null = $p.WaitForExit(4000); Start-Sleep 4
    "folder gone: $(-not (Test-Path "$d\app")), undo list kept: $(Test-Path "$d\data\changes.txt")"
}
catch { "STOPPED: $_" }
finally {
    if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id }
    Get-Process Shushit -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$d*" } | Stop-Process
    'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Shushit test', 'HKCU:\Software\Classes\SystemFileAssociations\.exe\shell\Shushit test', 'HKCU:\Software\Classes\lnkfile\shell\Shushit test' | ForEach-Object { if (Test-Path -LiteralPath $_) { Remove-Item -LiteralPath $_ -Recurse } }
    if (Test-Path "$d\data\problems.txt") { Get-Content "$d\data\problems.txt" }
    Remove-Item $d -Recurse
}
