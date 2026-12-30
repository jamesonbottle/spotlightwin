# Drives the published app with real keystrokes and keeps screenshots of each state.
param([string]$App = 'out/app/Spotlight.App.exe', [string]$Shots = 'out/shots')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace Ui -Name User32 -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)]
public static extern IntPtr FindWindow(string className, string title);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
[DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr window, out Rect rect);
[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
public static extern uint ExtractIconEx(string file, int index, IntPtr large, IntPtr small, uint count);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Rect rect);
[DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr window);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra);
public struct Rect { public int Left, Top, Right, Bottom; }
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
public struct IconId { public int Size; public IntPtr Window; public uint Id; public Guid Item; }
[DllImport("shell32.dll")] public static extern int Shell_NotifyIconGetRect(ref IconId icon, out Rect rect);
'@
$null = [Ui.User32]::SetProcessDPIAware()
New-Item -ItemType Directory -Force $Shots | Out-Null
$failures = @()

function Window { [Ui.User32]::FindWindow([NullString]::Value, 'Spotlight') }
function Visible { $w = Window; $w -ne [IntPtr]::Zero -and [Ui.User32]::IsWindowVisible($w) }
function Height {
    $rect = New-Object Ui.User32+Rect
    $null = [Ui.User32]::GetClientRect((Window), [ref]$rect)
    ($rect.Bottom - $rect.Top) / ([Ui.User32]::GetDpiForWindow((Window)) / 96)
}
function Frame {
    $outer = New-Object Ui.User32+Rect
    $inner = New-Object Ui.User32+Rect
    $null = [Ui.User32]::GetWindowRect((Window), [ref]$outer)
    $null = [Ui.User32]::GetClientRect((Window), [ref]$inner)
    ($outer.Right - $outer.Left - $inner.Right) + ($outer.Bottom - $outer.Top - $inner.Bottom)
}
function TrayIconShown {
    $icon = New-Object Ui.User32+IconId
    $icon.Size = [System.Runtime.InteropServices.Marshal]::SizeOf($icon)
    $icon.Window = Window
    $icon.Id = 1
    $rect = New-Object Ui.User32+Rect
    [Ui.User32]::Shell_NotifyIconGetRect([ref]$icon, [ref]$rect) -ge 0
}
function Wait-Until([scriptblock]$Condition, [int]$Seconds = 15) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while (-not (& $Condition)) {
        if ((Get-Date) -gt $deadline) { return $false }
        Start-Sleep -Milliseconds 200
    }
    $true
}
function Keys([string]$keys) { [System.Windows.Forms.SendKeys]::SendWait($keys); Start-Sleep -Milliseconds 900 }
function Check([bool]$ok, [string]$what) {
    Write-Host ($(if ($ok) { 'PASS ' } else { 'FAIL ' }) + $what)
    if (-not $ok) { $script:failures += $what }
}
function Shot([string]$name) {
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $full = New-Object System.Drawing.Bitmap $screen.Width, $screen.Height
    $graphics = [System.Drawing.Graphics]::FromImage($full)
    $graphics.CopyFromScreen(0, 0, 0, 0, $full.Size)
    $full.Save((Join-Path (Resolve-Path $Shots) "$name.png"))

    # A crop around the window, small enough to read from the log.
    $area = New-Object System.Drawing.Rectangle ([int](($screen.Width - 720) / 2)), ([int]($screen.Height * 0.18) - 40), 720, 520
    $area.Intersect($screen)
    $crop = $full.Clone($area, $full.PixelFormat)
    $jpeg = New-Object System.IO.MemoryStream
    $crop.Save($jpeg, [System.Drawing.Imaging.ImageFormat]::Jpeg)
    $text = [Convert]::ToBase64String($jpeg.ToArray())
    for ($at = 0; $at -lt $text.Length; $at += 4000) {
        Write-Host "SHOT $name $($text.Substring($at, [Math]::Min(4000, $text.Length - $at)))"
    }
    $graphics.Dispose(); $full.Dispose(); $crop.Dispose()
}

$theme = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
New-Item -Force $theme -ErrorAction SilentlyContinue | Out-Null
$probe = Join-Path $env:USERPROFILE 'spotlightprobe.txt'
Set-Content $probe 'probe'
function Indexers { @(Get-Process Spotlight.Indexer -ErrorAction SilentlyContinue).Count }

Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process -Force

$icons = [Ui.User32]::ExtractIconEx((Resolve-Path $App).Path, -1, [IntPtr]::Zero, [IntPtr]::Zero, 0)
Check ($icons -ge 1) "the program file carries an icon ($icons)"
function Start-App { Start-Process $App -PassThru }

# Files are searched only once Apps only is off.
$setting = Join-Path $env:LOCALAPPDATA 'Spotlight\search-files'
New-Item -ItemType Directory -Force (Split-Path $setting) | Out-Null
New-Item -ItemType File -Force $setting | Out-Null

foreach ($mode in 'light', 'dark') {
    Set-ItemProperty $theme AppsUseLightTheme ([int]($mode -eq 'light'))
    $process = Start-App
    try {
        Check (Wait-Until { Visible }) "$mode window appears"
        Start-Sleep -Seconds 3
        # A process started by a script may not get the foreground; the hotkey grants it, as for a user.
        Keys '% '
        if (-not (Visible)) { Keys '% ' }
        Shot "$mode-empty"
        Check ((Indexers) -eq 0) "$mode no indexer before the first search"
        Check ((Frame) -eq 0) "$mode window has no frame (extra pixels $(Frame))"
        # A right click in the query row opens the menu, which must reach below the window.
        $box = New-Object Ui.User32+Rect
        $null = [Ui.User32]::GetWindowRect((Window), [ref]$box)
        $null = [Ui.User32]::SetCursorPos($box.Left + 200, $box.Top + 36)
        [Ui.User32]::mouse_event(0x8, 0, 0, 0, [UIntPtr]::Zero)
        [Ui.User32]::mouse_event(0x10, 0, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Seconds 2
        Shot "$mode-menu"
        Keys '{ESC}'
        Check (Visible) "$mode closing the menu keeps the window"
        Keys 'co'
        Start-Sleep -Seconds 3
        Shot "$mode-results"
        Check ([Math]::Abs((Height) - 456) -le 1) "$mode eight rows fit (client height $(Height))"
        Keys '{DOWN}'
        Shot "$mode-selection"
        Keys '{ESC}'
        Check (Wait-Until { -not (Visible) }) "$mode Esc hides"
        if (Get-Process explorer -ErrorAction SilentlyContinue) {
            Check (TrayIconShown) "$mode tray icon is there"
        }
        # What the shell sends for a left click: WM_APP + 1 carrying NIN_SELECT.
        $null = [Ui.User32]::PostMessage((Window), 0x8001, [IntPtr]::Zero, [IntPtr]0x400)
        Start-Sleep -Seconds 1
        Check (-not (Visible)) "$mode a tray left click does nothing"
        # A right click: the same message carrying WM_CONTEXTMENU and the pointer position.
        $at = [IntPtr](200 -bor (200 -shl 16))
        $null = [Ui.User32]::PostMessage((Window), 0x8001, $at, [IntPtr]0x7B)
        Start-Sleep -Seconds 1
        Shot "$mode-tray-menu"
        Keys '{ESC}'
        Check (-not (Visible)) "$mode closing the tray menu leaves the window hidden"
        # A new Explorer has forgotten every icon; the app has to add its own again.
        if ($mode -eq 'light' -and (Get-Process explorer -ErrorAction SilentlyContinue)) {
            $old = @(Get-Process explorer).Id
            Stop-Process -Id $old -Force
            # Windows normally starts the shell again by itself.
            if (-not (Wait-Until { Get-Process explorer -ErrorAction SilentlyContinue | Where-Object Id -notin $old })) {
                Start-Process explorer.exe
            }
            Check (Wait-Until { TrayIconShown } 60) "tray icon returns after an Explorer restart"
            Start-Sleep -Seconds 5
        }
        Keys '% '
        Check (Wait-Until { Visible }) "$mode Alt+Space shows"
        Check ([Math]::Abs((Height) - 72) -le 1) "$mode query is cleared on reopen (height $(Height))"
        Keys 'zzqqxx'
        Shot "$mode-none"
        Keys '^a'
        Keys 'notepad'
        Start-Sleep -Seconds 2
        Shot "$mode-notepad"
        $before = @(Get-Process notepad -ErrorAction SilentlyContinue).Count
        Keys '{ENTER}'
        Check (Wait-Until { @(Get-Process notepad -ErrorAction SilentlyContinue).Count -gt $before }) "$mode Enter opens Notepad"
        Check (Wait-Until { -not (Visible) }) "$mode launch hides the window"
        $parents = @(Get-CimInstance Win32_Process -Filter "Name='notepad.exe'" | ForEach-Object {
            (Get-Process -Id $_.ParentProcessId -ErrorAction SilentlyContinue).ProcessName
        })
        Write-Host "Notepad parents: $($parents -join ', '); shell running: $(@(Get-Process explorer -ErrorAction SilentlyContinue).Count)"
        if (Get-Process explorer -ErrorAction SilentlyContinue) {
            Check ($parents -contains 'explorer') "$mode Explorer is the parent of what is launched"
        }
        Keys '% '
        Check (Wait-Until { Visible }) "$mode Alt+Space shows again"
        Check ((Indexers) -eq 1) "$mode indexer runs"
        # A copy the MSI put under Program Files starts the indexer through its task.
        if ($App -like "$env:ProgramFiles\*") {
            $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
            $task = Get-ScheduledTask -TaskName "Spotlight Indexer $sid" -ErrorAction SilentlyContinue
            Check ([bool]$task) "$mode the installed indexer has its task"
            if ($task -and (Indexers) -ne 1) {
                $info = $task | Get-ScheduledTaskInfo
                Write-Host ("Task: state {0}, result 0x{1:X8}" -f $task.State, $info.LastTaskResult)
            }
        }
        Keys 'spotlightprobe'
        Start-Sleep -Seconds 5
        Shot "$mode-file"
        $before = @(Get-Process notepad -ErrorAction SilentlyContinue).Count
        Keys '{ENTER}'
        Check (Wait-Until { @(Get-Process notepad -ErrorAction SilentlyContinue).Count -gt $before }) "$mode Enter opens a found file"
        Keys '% '
        Check (Wait-Until { Visible }) "$mode Alt+Space shows after a file"
        if ($mode -eq 'light') {
            Keys '^q'
        }
        else {
            $null = [Ui.User32]::PostMessage((Window), 0x8001, [IntPtr](200 -bor (200 -shl 16)), [IntPtr]0x7B)
            Start-Sleep -Seconds 1
            Keys '{DOWN}{ENTER}'
        }
        Check (Wait-Until { $process.HasExited }) "$mode quits (Ctrl+Q in light, tray menu in dark)"
        Check ([bool](Get-Process notepad -ErrorAction SilentlyContinue)) "$mode a launched program survives quit"
        Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process -Force
        Check (Wait-Until { (Indexers) -eq 0 }) "$mode indexer exits with the app"
    }
    finally {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
    }
}

# The history of those launches is on disk only encrypted, and this user can decrypt it.
& {
    $history = Join-Path $env:LOCALAPPDATA 'Spotlight\launches.bin'
    Add-Type -AssemblyName System.Security
    $text = ''
    if (Test-Path $history) {
        $bytes = [IO.File]::ReadAllBytes($history)
        Check (-not ([Text.Encoding]::UTF8.GetString($bytes) -match 'notepad')) 'launch history is not readable as text'
        $plain = [Security.Cryptography.ProtectedData]::Unprotect($bytes, $null, 'CurrentUser')
        $text = [Text.Encoding]::UTF8.GetString($plain)
    }
    Check ($text -match 'notepad') 'launch history decrypts for this user'
}

# Only apps, the default: no indexer, and shortcuts are found without it.
& {
    Remove-Item $setting -Force
    $shortcut = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'spotlightshortcut.lnk'
    $link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
    $link.TargetPath = Join-Path $env:SystemRoot 'System32\notepad.exe'
    $link.Save()
    $process = Start-App
    try {
        Check (Wait-Until { Visible }) "apps only window appears"
        Start-Sleep -Seconds 3
        Keys '% '
        if (-not (Visible)) { Keys '% ' }
        Keys 'spotlightshortcut'
        Start-Sleep -Seconds 2
        Shot 'apps-only'
        Check ((Indexers) -eq 0) "apps only starts no indexer"
        Keys '{ENTER}'
        Check (Wait-Until { Get-Process notepad -ErrorAction SilentlyContinue }) "apps only opens a desktop shortcut"
        Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process -Force
    }
    finally {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
        Remove-Item $shortcut -Force -ErrorAction SilentlyContinue
    }
}

if ($failures) { Write-Host "UI check failed: $($failures -join '; ')"; exit 1 }
