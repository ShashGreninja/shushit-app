# Runs the install script the way people do, "irm ... | iex", from a small server on this PC and into a folder of its own.
#   .\test-install.ps1 -Setup <ShushitSetup.exe>     changes nothing that is already installed
param([Parameter(Mandatory)]$Setup)
$Setup = (Resolve-Path $Setup).Path; $real = Join-Path $PSScriptRoot '..\site\install.ps1'
$d = Join-Path ([IO.Path]::GetTempPath()) "shushit script $([guid]::NewGuid().ToString('N'))"; $null = New-Item -ItemType Directory "$d\web"
$app = "$d\place\app"; $script:bad = 0
function Check($what, $ok) { if ($ok) { "ok    $what" } else { $script:bad++; "FAIL  $what" } }
function Get-Ours { @(Get-Process Shushit -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$app\Shushit.exe" }) }
function Swap($text, $old, $new) { if (-not $text.Contains($old)) { throw "The script no longer says $old" }; $text.Replace($old, $new) }
function Invoke-Script($shell, $name) { (& $shell -NoProfile -Command "irm http://127.0.0.1:$port/$name | iex; 'still here, ' + `$ErrorActionPreference") -join "`n" }
$port = Get-Random -Minimum 20000 -Maximum 40000
$server = Start-Job -ArgumentList $port, "$d\web" -ScriptBlock {
    param($port, $root)
    $l = New-Object Net.HttpListener; $l.Prefixes.Add("http://127.0.0.1:$port/"); $l.Start()
    while ($true) {
        $c = $l.GetContext(); $f = Join-Path $root $c.Request.Url.AbsolutePath.TrimStart('/')
        # GitHub Pages doesn't know .ps1 files either, and sends them as this
        $c.Response.ContentType = 'application/octet-stream'
        if ($f -like '*\stop') { $c.Response.Close(); return }
        if (Test-Path $f) { $b = [IO.File]::ReadAllBytes($f); $c.Response.OutputStream.Write($b, 0, $b.Length) } else { $c.Response.StatusCode = 404 }
        $c.Response.Close()
    }
}
try {
    $text = [IO.File]::ReadAllText($real)
    $address = [regex]::Match($text, "address = '([^']+)'").Groups[1].Value; $hash = [regex]::Match($text, "hash = '([^']+)'").Groups[1].Value
    Check 'the published address is HTTPS on GitHub' ($address -like 'https://github.com/ShashGreninja/shushit-site/releases/download/*/ShushitSetup.exe')
    Check 'the checksum is this installer''s' ((Get-FileHash $Setup).Hash -eq $hash)
    Check 'only plain characters, so every shell reads it the same' ($text -notmatch '[^\x00-\x7F]')
    $mine = Swap (Swap (Swap $text $address "http://127.0.0.1:$port/ShushitSetup.exe") "'--silent'" "'--silent', '--test', '`"$d\place`"'") `
        "Start-Process (Join-Path `$env:LOCALAPPDATA 'Programs\Shushit\Shushit.exe')" "Start-Process '$app\Shushit.exe' -ArgumentList '--settings', '`"$d\place\data\settings.txt`"'"
    [IO.File]::WriteAllText("$d\web\good.ps1", $mine); [IO.File]::WriteAllText("$d\web\wrong.ps1", $mine.Replace($hash, '0' * 64)); [IO.File]::WriteAllText("$d\web\missing.ps1", $mine.Replace('/ShushitSetup.exe', '/gone.exe'))
    Copy-Item $Setup "$d\web\ShushitSetup.exe"
    foreach ($shell in @('powershell') + @(if (Get-Command pwsh -ErrorAction SilentlyContinue) { 'pwsh' })) {
        "--- $shell"
        $said = Invoke-Script $shell 'wrong.ps1'
        Check 'stops when the file is a different one' ($said -like "*isn't the file we published*" -and -not (Test-Path $app))
        $said = Invoke-Script $shell 'missing.ps1'
        Check 'says so when there is nothing to download' ($said -notlike '*is installed*' -and -not (Test-Path $app))
        $said = Invoke-Script $shell 'good.ps1'
        Check 'installs it' ($said -like '*Shushit is installed*' -and (Test-Path "$app\Shushit.exe") -and (Test-Path "$app\Uninstall.exe") -and (Test-Path "$app\extension\manifest.json"))
        Check 'leaves the window and its settings alone' ($said -like '*still here, Continue')
        Start-Sleep 1; Check 'opens it' ((Get-Ours).Count -eq 1)
        Check 'leaves no download behind' (-not (Get-ChildItem ([IO.Path]::GetTempPath()) -Directory -Filter 'shushit-????????????????????????????????' | Where-Object { Test-Path "$($_.FullName)\ShushitSetup.exe" }))
        $p = Start-Process "$app\Uninstall.exe" -ArgumentList '--test', "`"$d\place`"", '--silent' -PassThru; $null = $p.WaitForExit(20000); Start-Sleep 4
        Check 'the usual uninstaller removes it' (-not (Test-Path $app) -and (Get-Ours).Count -eq 0)
    }
}
catch { $script:bad++; "STOPPED: $_" }
finally { Get-Ours | Stop-Process; try { $null = Invoke-WebRequest "http://127.0.0.1:$port/stop" -UseBasicParsing -TimeoutSec 5 } catch { }; $null = Wait-Job $server -Timeout 5; Remove-Job $server -Force; Remove-Item $d -Recurse -Force -ErrorAction SilentlyContinue }
"$script:bad problems"
