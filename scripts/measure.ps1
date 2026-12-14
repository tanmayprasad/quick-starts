# Memory and CPU of the running Quick Starts processes (private working set, as Task Manager shows it).
# -IdleSeconds 60 also reports the CPU each process used over that idle period.
param([int]$IdleSeconds = 0)

function Read-Usage {
    Get-Process QuickStarts* -ErrorAction SilentlyContinue | ForEach-Object {
        $perf = Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Filter "IDProcess=$($_.Id)"
        [pscustomobject]@{
            Id = $_.Id; Name = $_.ProcessName
            PrivateMB = [math]::Round($perf.WorkingSetPrivate / 1MB, 1)
            Threads = $_.Threads.Count; Handles = $_.HandleCount; CpuSeconds = [math]::Round($_.CPU, 2)
        }
    }
}

$before = @(Read-Usage)
if ($IdleSeconds -gt 0) {
    Start-Sleep -Seconds $IdleSeconds
    $after = @(Read-Usage)
    foreach ($row in $after) {
        $start = $before | Where-Object Id -eq $row.Id
        $row | Add-Member IdleCpuSeconds ([math]::Round($row.CpuSeconds - $start.CpuSeconds, 2))
    }
    $before = $after
}
$before | Format-Table -AutoSize | Out-String -Width 120
"total private: {0} MB" -f [math]::Round(($before | Measure-Object PrivateMB -Sum).Sum, 1)
