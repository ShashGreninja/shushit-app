# Installs, updates and uninstalls with the installer's own buttons, in a folder of its own and next to any real installation.
#   .\installer\tests\setup.ps1 .\bin\ShushitSetup.exe     takes about a minute. Changes no permission
#   -Pictures X     also saves pictures of the installer's window in folder X
param($setup, [string]$Pictures)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices; public static class Shot { [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr w, IntPtr dc, uint how); [DllImport("user32.dll")] public static extern bool SetProcessDPIAware(); }'
$null = [Shot]::SetProcessDPIAware()
$A = [Windows.Automation.AutomationElement]
$setup = (Resolve-Path $setup).Path
$d = Join-Path $env:TEMP "shushit setup $([guid]::NewGuid().ToString('N'))"; $null = New-Item -ItemType Directory "$d\data"
$app = "$d\app\Shushit.exe"; $entry = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Shushit test'
$verbs = 'HKCU:\Software\Classes\SystemFileAssociations\.exe\shell\Shushit test', 'HKCU:\Software\Classes\lnkfile\shell\Shushit test'
$script:bad = 0
function Check($what, $ok) { if ($ok) { "ok    $what" } else { $script:bad++; "FAIL  $what" } }
function Get-Window($id, $seconds = 15) {
    $until = (Get-Date).AddSeconds($seconds)
    do { $w = $A::RootElement.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, $id)); if ($w) { return $w }; Start-Sleep -Milliseconds 150 } while ((Get-Date) -lt $until)
    throw 'no window'
}
function Get-One($w, $id) { $w.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition $A::AutomationIdProperty, $id)) }
function Wait-Title($w, $title, $seconds = 60) {
    $until = (Get-Date).AddSeconds($seconds)
    do { $now = (Get-One $w 'SetupTitle').Current.Name; if ($now -eq $title) { return $true }; Start-Sleep -Milliseconds 150 } while ((Get-Date) -lt $until)
    "      it says: $now. $((Get-One $w 'SetupNote').Current.Name)" | Out-Host; $false
}
function Push($w, $id) { (Get-One $w $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Switch-Box($w, $id) { (Get-One $w $id).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle() }
function Save-Picture($p, $name) {
    if (-not $Pictures) { return }
    $null = New-Item -ItemType Directory -Force $Pictures; Start-Sleep -Milliseconds 400; $p.Refresh()
    $r = (Get-Window $p.Id).Current.BoundingRectangle
    $b = New-Object Drawing.Bitmap ([int]$r.Width), ([int]$r.Height); $g = [Drawing.Graphics]::FromImage($b); $dc = $g.GetHdc()
    $null = [Shot]::PrintWindow($p.MainWindowHandle, $dc, 2); $g.ReleaseHdc($dc); $b.Save((Join-Path (Resolve-Path $Pictures).Path "$name.png")); $g.Dispose(); $b.Dispose()
}
function Save-Settings($watch) { "version=2`r`nintroduced=True`r`nscanOnOpen=False`r`nwatch=$watch" | Set-Content "$d\data\settings.txt" -Encoding Ascii }
function Get-Ours { @(Get-Process Shushit -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $app }) }
function Start-Ours { $null = Start-Process $app -ArgumentList '--settings', "`"$d\data\settings.txt`"" -PassThru; Start-Sleep 3 }
try {
    '--- installing'
    $p = Start-Process $setup -ArgumentList '--test', "`"$d`"" -PassThru; $w = Get-Window $p.Id
    Check 'offers to install' (Wait-Title $w 'Install Shushit' 10)
    Check 'nothing extra is ticked for you' (-not ('Watch', 'Desktop' | Where-Object { (Get-One $w $_).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -ne 'Off' }))
    Save-Picture $p '1-install'
    Switch-Box $w 'Watch'; Switch-Box $w 'Desktop'
    Push $w 'Go'
    Check 'says it is installed' (Wait-Title $w 'Shushit is installed')
    Save-Picture $p '2-installed'
    Push $w 'Close'; $null = $p.WaitForExit(5000)
    Check 'ends with 0' ($p.ExitCode -eq 0)
    Check 'the app, extension, uninstaller and licences are there, and nothing else' (((Get-ChildItem "$d\app").Name -join ' ') -eq 'extension LICENSE.txt Outfit-OFL.txt Shushit.exe Uninstall.exe')
    $source = Get-ChildItem "$PSScriptRoot\..\..\extension" -File | Where-Object Name -ne 'README.md' | Get-FileHash
    Check 'the extension is complete' ((@((Get-ChildItem "$d\app\extension" | Get-FileHash).Hash) -join ' ') -eq ($source.Hash -join ' '))
    Start-Sleep 2
    Check 'watches, as asked' ((Get-Ours).Count -eq 1 -and (Select-String "$d\data\settings.txt" -Pattern '^watch=True' -Quiet))
    Check 'without a window' ((Get-Ours)[0].MainWindowHandle -eq 0)
    Check 'still explains itself when first opened' (Select-String "$d\data\settings.txt" -Pattern '^started=False' -Quiet)
    Check 'the desktop shortcut opens the app' ((New-Object -ComObject WScript.Shell).CreateShortcut("$d\desktop\Shushit.lnk").TargetPath -eq $app)
    Get-Ours | Stop-Process
    Check 'the shortcut opens the app' ((New-Object -ComObject WScript.Shell).CreateShortcut("$d\Shushit.lnk").TargetPath -eq $app)
    Check 'Windows lists it' ((Get-ItemProperty $entry).DisplayVersion -eq (Get-Item $app).VersionInfo.FileVersion.Substring(0, 5))
    Check 'both right-click entries are there' (@($verbs | Where-Object { (Get-ItemProperty -LiteralPath "$_\command").'(default)' -like "*$app*--shush*%1*" }).Count -eq 2)

    '--- updating while the app is open'
    Save-Settings 'False'; Start-Ours; $was = Get-Ours
    Check 'the app runs' ($was.Count -eq 1)
    # As if an older version had one more file, and a browser had added its own folder
    'old' | Set-Content "$d\app\extension\old.js"; $null = New-Item -ItemType Directory "$d\app\extension\_metadata"; 'x' | Set-Content "$d\app\extension\_metadata\rules"
    # As if someone had taken the entry away
    foreach ($v in $verbs) { Remove-Item -LiteralPath $v -Recurse }
    $p = Start-Process $setup -ArgumentList '--test', "`"$d`"", '--silent' -PassThru; $null = $p.WaitForExit(30000)
    Check 'updates without a window' ($p.ExitCode -eq 0)
    Start-Sleep 1
    Check 'closed the app' ((Get-Ours).Count -eq 0)
    Check 'leaves the right-click menu as it was' (-not (Test-Path -LiteralPath $verbs[0]))
    Check 'and the desktop shortcut' (Test-Path "$d\desktop\Shushit.lnk")
    Check 'leaves nothing old in the extension' (-not (Test-Path "$d\app\extension\old.js"))
    Check 'keeps the settings' ((Get-Content "$d\data\settings.txt") -contains 'introduced=True')

    '--- updating while it watches'
    Save-Settings 'True'; Start-Ours; $was = Get-Ours
    $p = Start-Process $setup -ArgumentList '--test', "`"$d`"", '--silent' -PassThru; $null = $p.WaitForExit(30000); Start-Sleep 2
    Check 'watches again afterwards' ((Get-Ours).Count -eq 1 -and (Get-Ours)[0].Id -ne $was[0].Id)

    '--- uninstalling while it watches'
    'keep me' | Set-Content "$d\data\something of mine.txt"
    $p = Start-Process "$d\app\Uninstall.exe" -ArgumentList '--test', "`"$d`"" -PassThru; $w = Get-Window $p.Id
    Check 'asks first' (Wait-Title $w 'Uninstall Shushit?' 10)
    Switch-Box $w 'Forget'
    Save-Picture $p '3-uninstall'
    Push $w 'Go'
    Check 'says it is gone' (Wait-Title $w 'Shushit is gone')
    Save-Picture $p '4-gone'
    Push $w 'Go'; $null = $p.WaitForExit(5000); Start-Sleep 5
    Check 'the app is closed' ((Get-Ours).Count -eq 0)
    Check 'its folder is gone' (-not (Test-Path "$d\app"))
    Check 'both shortcuts are gone' (-not (Test-Path "$d\Shushit.lnk") -and -not (Test-Path "$d\desktop\Shushit.lnk"))
    Check 'nothing is left in the registry' (-not (Test-Path $entry) -and -not (Test-Path -LiteralPath $verbs[0]) -and -not (Test-Path -LiteralPath $verbs[1]))
    Check 'its settings are gone, and only those' (((Get-ChildItem "$d\data").Name -join ' ') -eq 'something of mine.txt')
    Check 'nothing is left in Temp' (-not (Get-ChildItem $env:TEMP -Filter 'Shushit setup *' | Where-Object FullName -ne $d))
}
catch { $script:bad++; "STOPPED: $_" }
finally {
    if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id }
    Get-Ours | Stop-Process
    if (Test-Path "$d\data\problems.txt") { Get-Content "$d\data\problems.txt" }
    foreach ($k in @($entry) + $verbs) { if (Test-Path -LiteralPath $k) { Remove-Item -LiteralPath $k -Recurse } }
    Remove-Item $d -Recurse
}
"$script:bad problems"
