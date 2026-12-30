# The App gate's stability run, with hotkey latency and idle CPU. Started by hand: it takes minutes.
param([string]$App = 'out/app/Spotlight.App.exe', [int]$Cycles = 1000)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -Namespace Stress -Name User32 -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern IntPtr FindWindow(string className, string title);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
'@

function Visible {
    $window = [Stress.User32]::FindWindow([NullString]::Value, 'Spotlight')
    $window -ne [IntPtr]::Zero -and [Stress.User32]::IsWindowVisible($window)
}
# Milliseconds on the watch until the window reaches the wanted state, or -1.
function Wait-For([bool]$visible, [int]$limit = 5000, $watch = [System.Diagnostics.Stopwatch]::StartNew()) {
    while ((Visible) -ne $visible) {
        if ($watch.ElapsedMilliseconds -gt $limit) { return -1 }
        Start-Sleep -Milliseconds 2
    }
    $watch.ElapsedMilliseconds
}
function Keys([string]$keys) { [System.Windows.Forms.SendKeys]::SendWait($keys) }
# CPU and private memory of each process over an idle half minute, with its busiest threads.
function Report-Idle([string]$when) {
    Start-Sleep -Seconds 10
    # The indexer runs only once something has been searched.
    $processes = @(Get-Process Spotlight.App, Spotlight.Indexer -ErrorAction SilentlyContinue)
    $before = @{}
    $started = @{}
    foreach ($one in $processes) {
        $one.Refresh()
        $started[$one.Id] = $one.TotalProcessorTime.TotalSeconds
        foreach ($thread in $one.Threads) { $before["$($one.Id)/$($thread.Id)"] = $thread.TotalProcessorTime.TotalSeconds }
    }
    Start-Sleep -Seconds 30
    foreach ($one in $processes) {
        $one.Refresh()
        $busy = @(foreach ($thread in $one.Threads) {
            $thread.TotalProcessorTime.TotalSeconds - [double]$before["$($one.Id)/$($thread.Id)"]
        }) | Sort-Object -Descending
        # The process total includes threads that ended during the wait.
        $total = $one.TotalProcessorTime.TotalSeconds - $started[$one.Id]
        Write-Host ("STRESS {0} {1}: idle CPU {2:P2} of one core, top threads {3:F1} {4:F1} {5:F1} s, private {6} MB" -f `
            $when, $one.Name, ($total / 30), $busy[0], $busy[1], $busy[2], [int]($one.PrivateMemorySize64 / 1MB))
    }
}

# Measured with file search on, which is off by default.
$setting = Join-Path $env:LOCALAPPDATA 'Spotlight\search-files'
New-Item -ItemType Directory -Force (Split-Path $setting) | Out-Null
New-Item -ItemType File -Force $setting | Out-Null

$process = Start-Process $App -PassThru
try {
    if ((Wait-For $true 30000) -lt 0) { throw 'No window' }
    Start-Sleep -Seconds 15
    Keys '% '
    Start-Sleep -Seconds 1
    if (Visible) { Keys '{ESC}' }
    if ((Wait-For $false) -lt 0) { throw 'Window did not hide' }

    Report-Idle 'before'

    $latency = New-Object System.Collections.Generic.List[long]
    for ($cycle = 1; $cycle -le $Cycles; $cycle++) {
        $watch = [System.Diagnostics.Stopwatch]::StartNew()
        Keys '% '
        $shown = Wait-For $true 5000 $watch
        if ($shown -lt 0) { throw "Cycle ${cycle}: not shown" }
        $latency.Add($shown)
        Keys 'co'
        Keys '{ESC}'
        if ((Wait-For $false) -lt 0) { throw "Cycle ${cycle}: not hidden" }
        if ($process.HasExited) { throw "Cycle ${cycle}: app exited" }
        $process.Refresh()
        if (-not $process.Responding) { throw "Cycle ${cycle}: app hung" }
    }

    $sorted = $latency | Sort-Object
    Write-Host "STRESS $Cycles cycles passed"
    Write-Host "STRESS hotkey to visible: median $($sorted[[int]($Cycles / 2)]) ms, p95 $($sorted[[int]($Cycles * 0.95)]) ms"

    Report-Idle 'after'
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    Remove-Item $setting -Force
}
