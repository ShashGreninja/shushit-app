# Tries the extension together with the app, in a hidden browser. Build the app first.
#   .\extension\test\with-app.ps1 [folder the app was built into]
# The app's notes go to a temporary folder, and its registration with the browser is removed afterwards.
param([string]$Out = (Join-Path $PSScriptRoot '..\..\bin'))
$Out = (Resolve-Path $Out).Path
$key = 'HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.shushit.app'
if (Test-Path $key) { throw 'Website names are already on for this PC. Turn them off in the app first.' }
$folder = Join-Path $env:TEMP "shushit-app-$([guid]::NewGuid().ToString('N'))"
$null = New-Item -ItemType Directory $folder
# Stands in for the app, so that its files go to the temporary folder
$start = Join-Path $folder 'start.bat'
Set-Content $start "@echo off`r`n`"$Out\Shushit.exe`" --settings `"$folder\settings.txt`" %*" -Encoding Ascii
try {
    & "$Out\ScannerTests.exe" --link on $folder $start
    node (Join-Path $PSScriptRoot 'browser.mjs') app $folder
    $code = $LASTEXITCODE
}
finally {
    & "$Out\ScannerTests.exe" --link off $folder $start
    Remove-Item $folder -Recurse
}
exit $code