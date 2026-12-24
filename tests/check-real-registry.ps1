# Does a registry write from this shell reach the real registry, or a private per-app copy?
# Writes one harmless marker of its own, reads it back through the Windows management
# service (which runs outside any app's private view), then deletes it.
$ErrorActionPreference = 'Stop'
Add-Type -Namespace Native -Name Pkg -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
public static extern int GetCurrentPackageFullName(ref int length, System.Text.StringBuilder name);
'@
$len = 512
$sb = New-Object Text.StringBuilder $len
$rc = [Native.Pkg]::GetCurrentPackageFullName([ref]$len, $sb)
if ($rc -eq 0) { "Shell belongs to app package: $sb" } else { "Shell has no app package (code $rc)" }

$name = 'PrivacyAutopilotMarker'
$sub  = "Software\$name"
$sid  = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
try {
    $null = New-Item "HKCU:\$sub" -Force
    Set-ItemProperty "HKCU:\$sub" -Name Mark -Value 'hello'
    "This shell reads back: $((Get-Item "HKCU:\$sub").GetValue('Mark'))"
    $r = Invoke-CimMethod -Namespace root\default -ClassName StdRegProv -MethodName GetStringValue -Arguments @{ hDefKey = [uint32]2147483651; sSubKeyName = "$sid\$sub"; sValueName = 'Mark' }
    "Outside view reads: '$($r.sValue)' (code $($r.ReturnValue); 0 = found, 2 = missing)"
}
finally { Remove-Item "HKCU:\$sub" -Recurse -Force -Confirm:$false }
"Marker removed: $(-not (Test-Path "HKCU:\$sub"))"
