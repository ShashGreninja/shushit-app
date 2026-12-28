# Opens the Websites page with made-up sites and checks that it follows along, and that the problem log is kept.
#   .\app\tests\websites.ps1 .\bin\Shushit.exe     takes about 20 seconds. Never scans, and leaves the browser's registration alone
param([Parameter(Mandatory)]$exe)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$Automation = [Windows.Automation.AutomationElement]
$d = Join-Path $env:TEMP "shushit-websites-$([guid]::NewGuid().ToString('N'))"; $null = New-Item -ItemType Directory $d
'version=2', 'introduced=True', 'scanOnOpen=False' | Set-Content "$d\settings.txt" -Encoding Ascii
$sites = "$d\sites-chrome-0a1b2c3d.txt"; $hour = (Get-Date).AddHours(-1).ToString('s'); $now = (Get-Date).ToString('s')
"$hour|$hour|Location|www.maps.test" | Set-Content $sites -Encoding Ascii
$script:bad = 0
function Check($what, $ok) { if ($ok) { "ok   $what" } else { $script:bad++; "FAIL $what" } }
function Find-Id($id, $seconds = 8) {
    $until = (Get-Date).AddSeconds($seconds)
    do {
        $w = $Automation::RootElement.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition $Automation::ProcessIdProperty, $p.Id))
        $e = if ($w) { $w.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition $Automation::AutomationIdProperty, $id)) }
        if ($e) { return $e }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $until)
}
function Wait-Text($id, $like, $seconds = 6) { $until = (Get-Date).AddSeconds($seconds); do { $e = Find-Id $id 1; if ($e -and $e.Current.Name -like $like) { return $true }; Start-Sleep -Milliseconds 200 } while ((Get-Date) -lt $until); $false }
# The settings can't be read while this has them, which is a real problem for the log to note
$lock = [IO.File]::Open("$d\settings.txt", 'Open', 'Read', 'None')
$p = Start-Process $exe -ArgumentList '--settings', "`"$d\settings.txt`"" -PassThru
try {
    $until = (Get-Date).AddSeconds(8); while (-not (Test-Path "$d\problems.txt") -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 100 }
    $lock.Close()
    $said = if (Test-Path "$d\problems.txt") { Get-Content "$d\problems.txt" }
    Check "the log says what went wrong: $said" ("$said" -like '*Reading settings*IOException*' -and "$said" -notlike "*$env:USERPROFILE*")
    (Find-Id 'NavWebsites').GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Check 'the page is there without a scan having finished' (Wait-Text 'Sitemaps.test' 'maps.test. Details')
    Check 'it says which browser it hears from' (Wait-Text 'SiteSummary' 'Connected to Chrome.*')
    (Find-Id 'Sitemaps.test').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
    Check 'a site has its own details' (Wait-Text 'SiteUses' 'Location, Today*')
    $chrome = [bool](Get-Process chrome -ErrorAction Ignore)
    "$now||Camera|meet.test", "$hour|$hour|Location|www.maps.test" | Set-Content $sites -Encoding Ascii
    Check 'a site that starts shows up by itself' (Wait-Text 'Sitemeet.test' $(if ($chrome) { 'meet.test, in use now. Details' } else { 'meet.test. Details' }))
    Check 'and the open details stay' ([bool](Find-Id 'SiteUses' 1))
    "$now|$now|Camera|meet.test", "$hour|$hour|Location|www.maps.test" | Set-Content $sites -Encoding Ascii
    Check 'and so does its stopping' (Wait-Text 'Sitemeet.test' 'meet.test. Details')
    (Find-Id 'SiteFilterCamera').GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 500
    Check 'the filter leaves only the camera' ((Find-Id 'Sitemeet.test' 1) -and -not (Find-Id 'Sitemaps.test' 1))
    Remove-Item $sites
    Check 'and without any, it says how to set it up' (Wait-Text 'SitesTitle' 'See what each website uses')
    (Find-Id 'NavHome').GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $null = Start-Process $exe -ArgumentList '--settings', "`"$d\settings.txt`"", '--websites' -PassThru
    Check 'the installer can open this page' (Wait-Text 'SitesTitle' 'See what each website uses')
    Check 'the app is still running' (-not $p.HasExited)
}
finally {
    $lock.Close()
    if (-not $p.HasExited) { $null = $p.CloseMainWindow(); if (-not $p.WaitForExit(3000)) { Stop-Process -Id $p.Id } }
    Remove-Item $d -Recurse
}
if ($script:bad) { "$script:bad failed"; exit 1 }
'all passed'
