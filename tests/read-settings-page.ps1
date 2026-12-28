# What does a Settings privacy page expose to other programs? Read-only: presses nothing
# except the "Recent activity" expander. Prints app names, so the output is not saved here.
param([string]$Page = 'privacy-microphone', [int]$IdleSeconds = 4, [switch]$Everything)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -Path (Join-Path $PSScriptRoot 'SettingsWindow.cs')
[Win]::HandBack = $false
$AE = [System.Windows.Automation.AutomationElement]

if ([Win]::FindAnySettings() -ne [IntPtr]::Zero) { 'Settings is open, leaving it alone'; return }
$wait = [Diagnostics.Stopwatch]::StartNew()
while ([Win]::IdleSeconds() -lt $IdleSeconds) { if ($wait.Elapsed.TotalSeconds -gt 90) { 'PC stayed busy, nothing read'; return }; Start-Sleep -Milliseconds 300 }

function Show-Elements($label) {
    $all = $AE::FromHandle([Win]::Frame).FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition)
    "--- $label ($($all.Count) elements)"
    foreach ($e in $all) {
        $c = $e.Current
        if (-not $Everything -and -not $c.Name) { continue }
        $state = ''
        try { $state = "$($e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState)" } catch { }
        try { $state = "$($e.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Current.ExpandCollapseState)" } catch { }
        '{0,-9} id={1} | {2} | {3}' -f $c.ControlType.ProgrammaticName.Replace('ControlType.', ''), $c.AutomationId, $c.Name, $state
    }
}
[Win]::StartWatch($true, [Win]::GetForegroundWindow())
try {
    Start-Process "ms-settings:$Page"
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt 10 -and [Win]::FindAnySettings() -eq [IntPtr]::Zero) { Start-Sleep -Milliseconds 100 }
    Start-Sleep -Milliseconds 2500
    Show-Elements 'as opened'
    $exp = New-Object System.Windows.Automation.PropertyCondition($AE::IsExpandCollapsePatternAvailableProperty, $true)
    foreach ($e in $AE::FromHandle([Win]::Frame).FindAll('Descendants', $exp)) {
        if ($e.Current.AutomationId -match 'Activity|History|Recent') {
            $e.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
            Start-Sleep -Milliseconds 1500
            Show-Elements "after expanding $($e.Current.AutomationId)"
        }
    }
}
finally {
    $h = [Win]::FindAnySettings()
    if ($h -ne [IntPtr]::Zero) { $null = [Win]::PostMessage($h, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) }
    Start-Sleep -Seconds 1
    [Win]::StopWatch()
    "visible on screen for $([Math]::Round([Win]::SeenMs)) ms"
}
