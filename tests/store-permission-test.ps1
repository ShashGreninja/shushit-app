# Phase 0, test 1: can an ordinary (non-admin) program change a Store app's permission,
# and does Windows honour it?
# Target: microphone access for Snipping Tool. Only ever goes Allow -> Deny -> Allow.
# The microphone is never opened. The original value is restored in the finally block.

$ErrorActionPreference = 'Stop'
$cap    = 'microphone'
$family = 'Microsoft.ScreenSketch_8wekyb3d8bbwe'
$key    = "HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\$cap\$family"
$log    = Join-Path $PSScriptRoot 'store-permission-result.txt'
Set-Content -Path $log -Value "Started $(Get-Date -Format s)" -Encoding utf8

function Write-Log($text) { Write-Host $text; Add-Content -Path $log -Value $text -Encoding utf8 }
function Read-Stored { (Get-Item $key).GetValue('Value') }

$null = [Windows.Security.Authorization.AppCapabilityAccess.AppCapability, Windows.Security.Authorization.AppCapabilityAccess, ContentType = WindowsRuntime]
$null = [Windows.System.User, Windows.System, ContentType = WindowsRuntime]
$user = [Windows.System.User]::GetDefault()

function Start-Target {
    Start-Process "shell:AppsFolder\$family!App"
    foreach ($i in 1..40) {
        Start-Sleep -Milliseconds 250
        $p = Get-Process SnippingTool -ErrorAction Ignore | Select-Object -First 1
        if ($p) { return $p.Id }
    }
    throw 'Snipping Tool did not start'
}
function Read-Windows($id) {
    # Asks Windows itself, independently of the stored value
    [Windows.Security.Authorization.AppCapabilityAccess.AppCapability]::CreateWithProcessIdForUser($user, $cap, [uint32]$id).CheckAccess()
}

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
Write-Log "Running as administrator: $admin"

if (Get-Process SnippingTool -ErrorAction Ignore) { Write-Log 'ABORTED: Snipping Tool is already open'; return }
$original = Read-Stored
Write-Log "Original stored value: $original"
if ($original -ne 'Allow') { Write-Log 'ABORTED: expected Allow'; return }

$ids = @()
try {
    $id = Start-Target; $ids += $id
    Write-Log "1 before change            stored=$(Read-Stored) windows=$(Read-Windows $id)"

    Set-ItemProperty -Path $key -Name Value -Value 'Deny'
    $sw = [Diagnostics.Stopwatch]::StartNew()
    do { $state = Read-Windows $id; if ("$state" -like 'Denied*') { break }; Start-Sleep -Milliseconds 50 } while ($sw.ElapsedMilliseconds -lt 10000)
    Write-Log "2 after Deny, app open     stored=$(Read-Stored) windows=$state after=$($sw.ElapsedMilliseconds)ms"

    Stop-Process -Id $id -Confirm:$false
    Start-Sleep -Seconds 2
    $id = Start-Target; $ids += $id
    Write-Log "3 after app restart        stored=$(Read-Stored) windows=$(Read-Windows $id)"

    Start-Sleep -Seconds 20
    Write-Log "4 twenty seconds later     stored=$(Read-Stored) windows=$(Read-Windows $id)"
}
catch { Write-Log "ERROR: $($_.Exception.Message)" }
finally {
    Set-ItemProperty -Path $key -Name Value -Value $original
    Start-Sleep -Seconds 1
    $state = 'not checked'
    try { $state = Read-Windows $id } catch { }
    Write-Log "5 after restore            stored=$(Read-Stored) windows=$state"
    foreach ($x in $ids) { Stop-Process -Id $x -Confirm:$false -ErrorAction Ignore }
    Write-Log 'FINISHED'
}
