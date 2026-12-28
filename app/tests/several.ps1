# Switches several Store apps off at once with the app's own button, then presses "Undo all" and compares every permission.
#   .\app\tests\several.ps1 .\bin\Shushit.exe [most]     takes about a minute and a half, and the PC has to stay unlocked
#   .\app\tests\several.ps1 .\bin\Shushit.exe -Only microphone/Microsoft.ScreenSketch_8wekyb3d8bbwe     only that one switch
# Apps that are running are left alone, because Windows may close an app when its access changes.
param([Parameter(Mandatory)]$exe, $most = 5, [string]$Only)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$Automation = [Windows.Automation.AutomationElement]
$k = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore'
function Get-All { foreach ($c in Get-ChildItem $k) { foreach ($a in Get-ChildItem $c.PSPath) { $v = (Get-ItemProperty $a.PSPath -Name Value -ErrorAction Ignore).Value; if ($v) { "$($c.PSChildName)/$($a.PSChildName)=$v" } } } }
$busy = Get-Process | ForEach-Object { try { $_.Path } catch { } } | ForEach-Object { if ($_ -match '\\WindowsApps\\([^\\]+?)_[^\\]*__([^\\_]+)\\') { "$($Matches[1])_$($Matches[2])" } elseif ($_ -match '\\SystemApps\\([^\\]+)') { $Matches[1] } } | Sort-Object -Unique
$on = foreach ($c in 'microphone', 'webcam', 'location', 'graphicsCaptureWithoutBorder', 'graphicsCaptureProgrammatic') {
    if (Test-Path "$k\$c") { foreach ($a in Get-ChildItem "$k\$c") { if ((Get-ItemProperty $a.PSPath -Name Value -ErrorAction Ignore).Value -eq 'Allow' -and $a.PSChildName -like '*_*') { [pscustomobject]@{ Page = $c; App = $a.PSChildName; Key = "$c/$($a.PSChildName)" } } } }
}
$test = @($on | Where-Object { $busy -notcontains $_.App -and (-not $Only -or $_.Key -eq $Only) } | Select-Object -First $most)
if ($test.Count -lt $(if ($Only) { 1 } else { 2 })) { "only $($test.Count) switch could be tried, so nothing was"; exit }
"trying: $($test.Key -join ', ')"
$before = Get-All
function Get-Now { ($test | ForEach-Object { (Get-ItemProperty "$k\$($_.Page)\$($_.App)").Value } | Group-Object | ForEach-Object { "$($_.Count) $($_.Name)" }) -join ', ' }
function Wait-Now($value, $seconds) { $until = (Get-Date).AddSeconds($seconds); while ((Get-Now) -ne "$($test.Count) $value" -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 300 } }

# The rules allow everything except the switches to try, so nothing else can be ticked
$letter = @{ microphone = 'm'; webcam = 'c'; location = 'l'; graphicsCaptureWithoutBorder = 's'; graphicsCaptureProgrammatic = 's' }
$rules = $on.App | Sort-Object -Unique | ForEach-Object { $app = $_; $not = $test | Where-Object App -eq $app | ForEach-Object { $letter[$_.Page] }; "app=$(-join ('m', 'c', 'l', 's' | Where-Object { $not -notcontains $_ }))|$app|$app" }
$d = Join-Path $env:TEMP "shushit-several-$([guid]::NewGuid().ToString('N'))"; $null = New-Item -ItemType Directory $d
(@('version=2', 'introduced=True', 'scanOnOpen=True', 'preset=Relaxed') + $rules) | Set-Content "$d\settings.txt" -Encoding Ascii
$p = Start-Process $exe -ArgumentList '--settings', "`"$d\settings.txt`"" -PassThru
function Find-Id($id, $seconds = 10) {
    $until = (Get-Date).AddSeconds($seconds)
    do {
        $w = $Automation::RootElement.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition $Automation::ProcessIdProperty, $p.Id))
        $e = if ($w) { $w.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition $Automation::AutomationIdProperty, $id)) }
        if ($e -and $e.Current.IsEnabled) { return $e }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $until)
    throw "never saw $id"
}
function Push($id, $seconds = 10) {
    $e = Find-Id $id $seconds; $q = $null
    if ($e.TryGetCurrentPattern([Windows.Automation.InvokePattern]::Pattern, [ref]$q)) { $q.Invoke() } elseif ($e.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern, [ref]$q)) { $q.Select() } else { throw "can't press $id" }
}
try {
    Start-Sleep 2; $null = Find-Id 'Scan' 40; Push 'NavAccess'; Start-Sleep 1
    $button = (Find-Id 'SwitchOff').Current.Name; "button: $button"
    if ($button -ne "Switch off $($test.Count)") { throw 'the page offers something else, so nothing was pressed' }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    Push 'SwitchOff'; Wait-Now 'Deny' 60; "all off: $(Get-Now), $([int]$clock.Elapsed.TotalSeconds) s"
    $null = Find-Id 'Scan' 60; Start-Sleep 1; "the app says: $((Find-Id 'AccessSummary').Current.Name)"
    $clock.Restart()
    Push 'UndoAll'; Wait-Now 'Allow' 60; "undone: $(Get-Now), $([int]$clock.Elapsed.TotalSeconds) s"
    $null = Find-Id 'Scan' 60; Start-Sleep 1; "the app says: $((Find-Id 'AccessSummary').Current.Name)"
}
catch { "STOPPED: $_" }
finally {
    if ((Get-Now) -ne "$($test.Count) Allow") {
        "NOT RESTORED YET ($(Get-Now)), trying Undo all"
        try {
            if ($p.HasExited) { "the app had stopped by itself, exit code $($p.ExitCode)"; $p = Start-Process $exe -ArgumentList '--settings', "`"$d\settings.txt`"" -PassThru; Start-Sleep 2 }
            $null = Find-Id 'Scan' 60; Push 'NavAccess'; Push 'UndoAll'; Wait-Now 'Allow' 60; $null = Find-Id 'Scan' 60
        } catch { "undo: $_" }
    }
    $diff = Compare-Object $before (Get-All); if ($diff) { $diff | ForEach-Object { "CHANGED $($_.SideIndicator) $($_.InputObject)" } } else { "all $($before.Count) stored permissions are as they were" }
    if (-not $p.HasExited) { $null = $p.CloseMainWindow(); if (-not $p.WaitForExit(3000)) { Stop-Process -Id $p.Id } }
    Remove-Item $d -Recurse
}
