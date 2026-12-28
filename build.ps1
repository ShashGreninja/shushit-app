# Builds with the C# compiler that comes with Windows, so there's no SDK to install.
#   .\build.ps1          tests, then the scanner and its command-line version
#   .\build.ps1 -Live    also scans this PC and prints the result
#   .\build.ps1 -Out X   builds into folder X, for when the scanner in bin is open
#   .\build.ps1 -Store   the Microsoft Store version, which can't switch anything off
#   .\build.ps1 -Screenshots    retakes the Store screenshots, with made-up apps
#   .\build.ps1 -Pictures X     the same for the full version, into folder X
param([switch]$Live, [switch]$Screenshots, [string]$Pictures, [switch]$Store, [string]$Out = (Join-Path $PSScriptRoot 'bin'))
if ($Pictures) { $Screenshots = $true } elseif ($Screenshots) { $Store = $true }
if ($Screenshots) { $Out = Join-Path $PSScriptRoot 'bin\screenshots' }
$ErrorActionPreference = 'Stop'
$fw  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$src = Join-Path $PSScriptRoot 'src\Scanner'
$null = New-Item -ItemType Directory -Force $out

$refs = 'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'WPF\UIAutomationClient.dll', 'WPF\UIAutomationTypes.dll', 'System.Xaml.dll', 'System.Core.dll', 'System.Xml.dll', 'System.Management.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Web.Extensions.dll', 'System.dll' |
    ForEach-Object { "/r:$(Join-Path $fw $_)" }
$common = @('/nologo', '/optimize+', '/warn:4', '/warnaserror+', '/codepage:65001', "/win32manifest:$src\app.manifest") + $refs
$edition = if ($Store) { '/define:STORE' } else { "$src\Switching.cs", "$src\Access.cs", "$src\Sites.cs", "$src\Websites.cs", "$src\Startup.cs", "$src\Starts.cs", "$src\Away.cs", "$src\Shush.cs", "$src\ShushMode.cs", "$src\Outside.cs" }
$logic = "$src\Report.cs", "$src\Problems.cs", "$src\SettingsReader.cs", "$src\AppTable.cs", "$src\ProgramInfo.cs", "$src\Settings.cs", "$src\Clues.cs", "$src\Insights.cs", "$src\Live.cs", "/res:$src\KnownApps.txt,KnownApps.txt"
$cli = "$PSScriptRoot\src\Cli\Cli.cs"

& $csc @common /target:exe /main:ScannerTests "/out:$out\ScannerTests.exe" $logic $cli "$src\Access.cs" "$src\Sites.cs" "$src\Startup.cs" "$src\Starts.cs" "$src\Shush.cs" "$src\Outside.cs" "$PSScriptRoot\tests\scanner\ScannerTests.cs"
if ($LASTEXITCODE) { throw 'The tests did not compile' }
& "$out\ScannerTests.exe"
if ($LASTEXITCODE) { throw 'Tests failed' }

# In a folder of its own, because Windows sees shushit.exe and Shushit.exe as the same name
$null = New-Item -ItemType Directory -Force "$out\cli"
& $csc @common /target:exe "/out:$out\cli\shushit.exe" "/win32icon:$src\app.ico" $logic $cli "$src\Access.cs" "$src\Sites.cs" "$src\Starts.cs"
if ($LASTEXITCODE) { throw 'The command-line version did not compile' }

if (Test-Path "$src\App.cs") {
    # Colours and styles share one list of names, and a clash only shows up as a crash
    $colours = [regex]::Matches([IO.File]::ReadAllText("$src\App.cs"), '(?:Color|Gradient)\("(\w+)"') | ForEach-Object { $_.Groups[1].Value }
    $clash = [regex]::Matches([IO.File]::ReadAllText("$src\MainWindow.xaml"), 'x:Key="(\w+)"') | ForEach-Object { $_.Groups[1].Value } | Where-Object { $colours -contains $_ }
    if ($clash) { throw "Both a colour and a style: $clash" }
    # WPF only loads fonts from a resource with this name
    $fonts = "$out\Shushit.g.resources"
    $writer = New-Object System.Resources.ResourceWriter $fonts
    foreach ($f in Get-ChildItem "$src\fonts\*.ttf") { $writer.AddResource("fonts/$($f.Name.ToLower())", (New-Object IO.MemoryStream (, [IO.File]::ReadAllBytes($f.FullName)))) }
    $writer.Close()
    $camera = if ($Screenshots) { "$PSScriptRoot\store\Screenshots.cs", '/main:Shushit.Screenshots' }
    & $csc @common /target:winexe "/out:$out\Shushit.exe" "/win32icon:$src\app.ico" "/res:$src\MainWindow.xaml,MainWindow.xaml" "/res:$fonts,Shushit.g.resources" $logic "$src\AppIcon.cs" "$src\Charts.cs" "$src\App.cs" "$src\Pages.cs" "$src\Pieces.cs" "$src\Watching.cs" $edition $camera
    Remove-Item $fonts
    if ($LASTEXITCODE) { throw 'The scanner did not compile' }
    "Built $out\Shushit.exe ($([Math]::Round((Get-Item "$out\Shushit.exe").Length / 1KB)) KB)"
}
if ($Screenshots) {
    $listing = if ($Pictures) { [IO.Path]::GetFullPath($Pictures) } else { Join-Path $PSScriptRoot 'store\listing' }
    $null = New-Item -ItemType Directory -Force $listing
    $shots = Start-Process "$out\Shushit.exe" -ArgumentList "`"$listing`"" -PassThru -Wait
    if ($shots.ExitCode) { throw "The screenshots failed. See error.txt in $listing" }
    "Took $(@(Get-ChildItem "$listing\?-*.png").Count) screenshots"
}
if ($Live) { & "$out\ScannerTests.exe" --live }
