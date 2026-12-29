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
# Milliseconds until the window reaches the wanted state, or -1.
function Wait-For([bool]$visible, [int]$limit = 5000) {
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    while ((Visible) -ne $visible) {
        if ($watch.ElapsedMilliseconds -gt $limit) { return -1 }
        Start-Sleep -Milliseconds 2
    }
    $watch.ElapsedMilliseconds
}
function Keys([string]$keys) { [System.Windows.Forms.SendKeys]::SendWait($keys) }

$process = Start-Process $App -PassThru
try {
    if ((Wait-For $true 30000) -lt 0) { throw 'No window' }
    Start-Sleep -Seconds 15
    Keys '% '
    Start-Sleep -Seconds 1
    if (Visible) { Keys '{ESC}' }
    if ((Wait-For $false) -lt 0) { throw 'Window did not hide' }

    $latency = New-Object System.Collections.Generic.List[long]
    for ($cycle = 1; $cycle -le $Cycles; $cycle++) {
        Keys '% '
        $shown = Wait-For $true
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

    Start-Sleep -Seconds 10
    $processes = @(Get-Process Spotlight.App, Spotlight.Indexer)
    $before = ($processes | Measure-Object -Property CPU -Sum).Sum
    Start-Sleep -Seconds 30
    $processes | ForEach-Object { $_.Refresh() }
    $after = ($processes | Measure-Object -Property CPU -Sum).Sum
    Write-Host ("STRESS idle CPU over 30 s: {0:P2} of one core" -f (($after - $before) / 30))
    $processes | ForEach-Object { Write-Host "STRESS $($_.Name) private memory $([int]($_.PrivateMemorySize64 / 1MB)) MB" }
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
}
