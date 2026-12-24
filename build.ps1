# Builds with the C# compiler that comes with Windows, so there's no SDK to install.
#   .\build.ps1          tests, then the scanner
#   .\build.ps1 -Live    also scans this PC and prints the result
#   .\build.ps1 -Out X   builds into folder X, for when the scanner in bin is open
param([switch]$Live, [string]$Out = (Join-Path $PSScriptRoot 'bin'))
$ErrorActionPreference = 'Stop'
$fw  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$src = Join-Path $PSScriptRoot 'src\Scanner'
$null = New-Item -ItemType Directory -Force $out

$refs = 'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'WPF\UIAutomationClient.dll', 'WPF\UIAutomationTypes.dll', 'System.Xaml.dll', 'System.Core.dll', 'System.Xml.dll', 'System.Management.dll', 'System.dll' |
    ForEach-Object { "/r:$(Join-Path $fw $_)" }
$common = @('/nologo', '/optimize+', '/warn:4', '/warnaserror+', '/codepage:65001', "/win32manifest:$src\app.manifest") + $refs
$logic = "$src\Report.cs", "$src\SettingsReader.cs", "$src\AppTable.cs", "$src\ProgramInfo.cs", "$src\Settings.cs", "$src\Clues.cs", "/res:$src\KnownApps.txt,KnownApps.txt"

& $csc @common /target:exe "/out:$out\ScannerTests.exe" $logic "$PSScriptRoot\tests\scanner\ScannerTests.cs"
if ($LASTEXITCODE) { throw 'The tests did not compile' }
& "$out\ScannerTests.exe"
if ($LASTEXITCODE) { throw 'Tests failed' }

if (Test-Path "$src\App.cs") {
    & $csc @common /target:winexe "/out:$out\PrivacyScanner.exe" "/res:$src\MainWindow.xaml,MainWindow.xaml" $logic "$src\AppIcon.cs" "$src\App.cs" "$src\Pages.cs"
    if ($LASTEXITCODE) { throw 'The scanner did not compile' }
    "Built $out\PrivacyScanner.exe ($([Math]::Round((Get-Item "$out\PrivacyScanner.exe").Length / 1KB)) KB)"
}
if ($Live) { & "$out\ScannerTests.exe" --live }
