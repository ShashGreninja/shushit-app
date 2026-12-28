# Measures what watching costs: processor time, memory and network connections. Uses its own settings and changes nothing.
#   .\app\tests\watching-cost.ps1 .\bin\Shushit.exe [seconds]
param([Parameter(Mandatory)]$exe, $seconds = 45)
$d = Join-Path $env:TEMP "shushit-cost-$([guid]::NewGuid().ToString('N'))"; $null = New-Item -ItemType Directory $d
"version=2`r`nwatch=True`r`nscanOnOpen=False`r`nintroduced=True" | Set-Content "$d\settings.txt" -Encoding Ascii
$p = Start-Process $exe -ArgumentList '--settings', "`"$d\settings.txt`"", '--watch' -PassThru
try {
    # Starting up is not part of watching
    Start-Sleep 8; $p.Refresh(); $from = $p.TotalProcessorTime.TotalMilliseconds; $clock = [Diagnostics.Stopwatch]::StartNew(); $calls = @()
    while ($clock.Elapsed.TotalSeconds -lt $seconds) {
        $calls += Get-NetTCPConnection -OwningProcess $p.Id -ErrorAction SilentlyContinue | ForEach-Object { "$($_.RemoteAddress):$($_.RemotePort)" }
        $calls += Get-NetUDPEndpoint -OwningProcess $p.Id -ErrorAction SilentlyContinue | ForEach-Object { "udp $($_.LocalPort)" }
        Start-Sleep 1
    }
    $p.Refresh(); $ms = $p.TotalProcessorTime.TotalMilliseconds - $from
    "processor: {0:n0} ms in {1:n0} s, {2:n2}% of one core" -f $ms, $clock.Elapsed.TotalSeconds, ($ms / $clock.Elapsed.TotalMilliseconds * 100)
    "memory: {0:n0} MB of its own" -f ($p.PrivateMemorySize64 / 1MB)
    "network connections seen: $(if ($calls) { ($calls | Sort-Object -Unique) -join ', ' } else { 'none' })"
}
finally { if (-not $p.HasExited) { Stop-Process -Id $p.Id; $p.WaitForExit() }; Remove-Item $d -Recurse }
