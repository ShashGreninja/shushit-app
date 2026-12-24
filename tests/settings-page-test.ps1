# Control for test 1: flip the same permission through the Windows Settings page,
# matched by exact app ID, and see whether Windows honours that. Restores it at the end.
$ErrorActionPreference = 'Stop'
$cap    = 'microphone'
$family = 'Microsoft.ScreenSketch_8wekyb3d8bbwe'
$key    = "HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\$cap\$family"
$log    = Join-Path $PSScriptRoot 'settings-page-result.txt'
Set-Content -Path $log -Value "Started $(Get-Date -Format s)" -Encoding utf8
function Write-Log($text) { Write-Host $text; Add-Content -Path $log -Value $text -Encoding utf8 }
function Read-Stored { (Get-Item $key).GetValue('Value') }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$null = [Windows.Security.Authorization.AppCapabilityAccess.AppCapability, Windows.Security.Authorization.AppCapabilityAccess, ContentType = WindowsRuntime]
$null = [Windows.System.User, Windows.System, ContentType = WindowsRuntime]
$user = [Windows.System.User]::GetDefault()

function Read-Windows($id) {
    try { [Windows.Security.Authorization.AppCapabilityAccess.AppCapability]::CreateWithProcessIdForUser($user, $cap, [uint32]$id).CheckAccess() }
    catch { 'app closed' }
}
function Start-Target {
    $p = Get-Process SnippingTool -ErrorAction Ignore | Select-Object -First 1
    if ($p) { return $p.Id }
    Start-Process "shell:AppsFolder\$family!App"
    foreach ($i in 1..40) {
        Start-Sleep -Milliseconds 250
        $p = Get-Process SnippingTool -ErrorAction Ignore | Select-Object -First 1
        if ($p) { return $p.Id }
    }
    throw 'Snipping Tool did not start'
}
function Get-Switch {
    $c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, "${family}_ToggleSwitch")
    foreach ($i in 1..40) {
        $w = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty, 'ApplicationFrameWindow')
        foreach ($win in [System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $w)) {
            $e = $win.FindFirst('Descendants', $c)
            if ($e) { return $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern) }
        }
        Start-Sleep -Milliseconds 250
    }
    throw 'Switch not found'
}
function Set-Switch($wanted) {
    $s = Get-Switch
    if ("$($s.Current.ToggleState)" -ne $wanted) { $s.Toggle() }
}
function Wait-Windows($id, $pattern) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    do { $st = Read-Windows $id; if ("$st" -like $pattern) { break }; Start-Sleep -Milliseconds 50 } while ($sw.ElapsedMilliseconds -lt 10000)
    "$st after=$($sw.ElapsedMilliseconds)ms"
}

if (Get-Process SnippingTool -ErrorAction Ignore) { Write-Log 'ABORTED: Snipping Tool is already open'; return }
if ((Read-Stored) -ne 'Allow') { Write-Log 'ABORTED: expected Allow'; return }
try {
    $id = Start-Target
    Start-Process 'ms-settings:privacy-microphone'
    Start-Sleep -Seconds 3
    Write-Log "1 before change            stored=$(Read-Stored) windows=$(Read-Windows $id)"
    Set-Switch 'Off'
    $r = Wait-Windows $id 'Denied*'
    Write-Log "2 after switch off         stored=$(Read-Stored) windows=$r"
    Stop-Process -Id $id -Confirm:$false -ErrorAction Ignore
    Start-Sleep -Seconds 2
    $id = Start-Target
    Write-Log "3 after app restart        stored=$(Read-Stored) windows=$(Read-Windows $id)"
}
catch { Write-Log "ERROR: $($_.Exception.Message)" }
finally {
    try { Set-Switch 'On' } catch { Write-Log "RESTORE FAILED: $($_.Exception.Message)" }
    $id = Start-Target
    $r = Wait-Windows $id 'Allowed'
    Write-Log "4 after switch back on     stored=$(Read-Stored) windows=$r"
    Stop-Process -Id $id -Confirm:$false -ErrorAction Ignore
    Write-Log 'FINISHED'
}
