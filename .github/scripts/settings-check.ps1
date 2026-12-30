# Records what the menu's two switches write, then checks that an upgrade keeps the saved data and an
# uninstall removes it.
param(
    [Parameter(Mandatory)][ValidateSet('Record', 'Kept', 'Gone')][string]$Phase,
    [string]$App = "$env:ProgramFiles\Spotlight\Spotlight.App.exe",
    [string]$Out = 'out/settings'
)

$ErrorActionPreference = 'Stop'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$searchFiles = Join-Path $env:LOCALAPPDATA 'Spotlight\search-files'

function RunValue { (Get-ItemProperty $runKey -Name Spotlight -ErrorAction SilentlyContinue).Spotlight }

if ($Phase -ne 'Record') {
    $expected = $Phase -eq 'Kept'
    $found = @{
        'Run value' = [bool](RunValue)
        'search-files file' = Test-Path $searchFiles
        # Written by the earlier UI check: the launch history and the indexer's folder.
        'launch history' = Test-Path (Join-Path $env:LOCALAPPDATA 'Spotlight\launches.bin')
        'index folder' = Test-Path (Join-Path $env:ProgramData 'Spotlight')
    }
    if (-not $expected) { $found['user folder'] = Test-Path (Join-Path $env:LOCALAPPDATA 'Spotlight') }
    $wrong = @($found.Keys | Where-Object { $found[$_] -ne $expected })
    $found.GetEnumerator() | ForEach-Object { Write-Host "$($_.Key) present: $($_.Value)" }
    if ($wrong) { Write-Host "Expected ${Phase}: $($wrong -join ', ')"; exit 1 }
    exit 0
}

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -Namespace Settings -Name User32 -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern IntPtr FindWindow(string className, string title);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Rect rect);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra);
public struct Rect { public int Left, Top, Right, Bottom; }
'@
$null = [Settings.User32]::SetProcessDPIAware()
New-Item -ItemType Directory -Force $Out | Out-Null

# Every registry value of the user, and every file in the folders a program keeps state in.
function Snapshot {
    $export = Join-Path $env:TEMP 'spotlight-hkcu.reg'
    reg.exe export HKCU $export /y | Out-Null
    $key = ''
    foreach ($line in Get-Content $export) {
        if ($line.StartsWith('[')) { $key = $line } elseif ($line) { "registry $key $line" }
    }
    Remove-Item $export
    Get-ChildItem $env:LOCALAPPDATA, $env:APPDATA, $env:ProgramData -Recurse -File -Force -ErrorAction SilentlyContinue |
        Where-Object FullName -notlike "$env:TEMP\*" |
        ForEach-Object { "file $($_.FullName) $($_.LastWriteTimeUtc.Ticks)" }
}

$before = [Collections.Generic.HashSet[string]]::new([string[]]@(Snapshot))
$process = Start-Process $App -PassThru
try {
    $deadline = (Get-Date).AddSeconds(30)
    do {
        Start-Sleep -Milliseconds 500
        $window = [Settings.User32]::FindWindow([NullString]::Value, 'Spotlight')
    } until (($window -ne [IntPtr]::Zero -and [Settings.User32]::IsWindowVisible($window)) -or (Get-Date) -gt $deadline)
    Start-Sleep -Seconds 3

    $box = New-Object Settings.User32+Rect
    $null = [Settings.User32]::GetWindowRect($window, [ref]$box)
    $null = [Settings.User32]::SetCursorPos($box.Left + 200, $box.Top + 36)
    [Settings.User32]::mouse_event(0x8, 0, 0, 0, [UIntPtr]::Zero)
    [Settings.User32]::mouse_event(0x10, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Seconds 2

    $automation = [System.Windows.Automation.AutomationElement]
    foreach ($name in 'Start with Windows', 'Apps only') {
        # Apps only is on until turned off.
        $initial = if ($name -eq 'Apps only') { 'On' } else { 'Off' }
        $condition = [System.Windows.Automation.AndCondition]::new(
            [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $name),
            [System.Windows.Automation.PropertyCondition]::new($automation::ClassNameProperty, 'ToggleSwitch'))
        $switch = $automation::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if (-not $switch) { throw "No '$name' switch" }
        $toggle = $switch.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
        if ($toggle.Current.ToggleState -ne $initial) { throw "'$name' does not start $initial" }
        $toggle.Toggle()
        Start-Sleep -Seconds 1
    }
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force; $process.WaitForExit() }
}

$changed = @(Snapshot | Where-Object { -not $before.Contains($_) })
$changed | Set-Content (Join-Path $Out 'all-changes.txt')
$ours = @($changed | Where-Object { $_ -match 'Spotlight' })
$ours | Set-Content (Join-Path $Out 'spotlight-changes.txt')
$ours | ForEach-Object { Write-Host $_ }

# If the program comes to save elsewhere, the uninstaller and this check have to follow.
if (-not ($ours -match '\\CurrentVersion\\Run\] "Spotlight"=')) { Write-Host 'No Run value recorded'; exit 1 }
if (-not ($ours -match '\\Spotlight\\search-files ')) { Write-Host 'No search-files file recorded'; exit 1 }
