# Tries the extension together with the app, in a hidden browser. Build the app first.
#   .\extension\test\with-app.ps1 [folder the app was built into]
# The app's notes go to a temporary folder, and its registration with the browser is removed afterwards.
# If website names are already on for this PC, it only borrows Edge's registration, and Chrome keeps working.
param([string]$Out = (Join-Path $PSScriptRoot '..\..\bin'))
$Out = (Resolve-Path $Out).Path
$key = 'HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.shushit.app'
$edge = $key.Replace('Google\Chrome', 'Microsoft\Edge')
$borrow = Test-Path $key
$before = if (Test-Path $edge) { (Get-Item $edge).GetValue('') }
$folder = Join-Path $env:TEMP "shushit-app-$([guid]::NewGuid().ToString('N'))"
$null = New-Item -ItemType Directory $folder
# Stands in for the app, so that its files go to the temporary folder
$start = Join-Path $folder 'start.bat'
Set-Content $start "@echo off`r`n`"$Out\Shushit.exe`" --settings `"$folder\settings.txt`" %*" -Encoding Ascii
try {
    if ($borrow) {
        $env:BROWSER = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
        & "$Out\ScannerTests.exe" --link file $folder $start
        $null = New-Item $edge -Force -Value "$folder\browser.json"
    }
    else { & "$Out\ScannerTests.exe" --link on $folder $start }
    node (Join-Path $PSScriptRoot 'browser.mjs') app $folder
    $code = $LASTEXITCODE
}
finally {
    if (-not $borrow) { & "$Out\ScannerTests.exe" --link off $folder $start }
    elseif ($before) { $null = New-Item $edge -Force -Value $before }
    else { Remove-Item $edge }
    Remove-Item $folder -Recurse
}
exit $code