# Drives the published app with real keystrokes and keeps screenshots of each state.
param([string]$App = 'out/app/Spotlight.App.exe', [string]$Shots = 'out/shots')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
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
[DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint action, uint param, IntPtr value, uint flags);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra);
[DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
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
# Whether the window shows this text; hidden elements are not in the tree.
function Says([string]$text) {
    $named = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), $text
    [bool][System.Windows.Automation.AutomationElement]::FromHandle((Window)).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $named)
}
# The names of the rows from the top of the list down.
function Rows-Shown {
    $of = { param($type) New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ControlTypeProperty), $type }
    $root = [System.Windows.Automation.AutomationElement]::FromHandle((Window))
    $list = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (& $of ([System.Windows.Automation.ControlType]::List)))
    # Rows scrolled out are still laid out, above the list.
    $top = $list.Current.BoundingRectangle.Top - 1
    $list.FindAll([System.Windows.Automation.TreeScope]::Children, (& $of ([System.Windows.Automation.ControlType]::ListItem))) |
        Where-Object { $_.Current.BoundingRectangle.Top -ge $top } |
        Sort-Object { $_.Current.BoundingRectangle.Top } |
        ForEach-Object { $_.Current.Name }
}
# Negative turns toward the user, down the list; 120 is one notch.
function Wheel([int]$delta) {
    [Ui.User32]::mouse_event(0x800, 0, 0, [BitConverter]::ToUInt32([BitConverter]::GetBytes($delta), 0), [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 100
}
function Full-Size { [Math]::Abs((Height) - 456) -le 1 }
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
# A key down or up; 1 marks the Windows key as extended, 2 releases.
function Key([byte]$key, [uint32]$flags) { [Ui.User32]::keybd_event($key, 0, $flags, [UIntPtr]::Zero); Start-Sleep -Milliseconds 100 }
function Tap-Win { Key 0x5B 1; Key 0x5B 3; Start-Sleep -Milliseconds 900 }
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
    $area = New-Object System.Drawing.Rectangle ([int](($screen.Width - 720) / 2)), ([int]($screen.Height * 0.18) - 40), 720, 560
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

# File search is off by default; the runs below turn it on.
$settings = Join-Path $env:LOCALAPPDATA 'Spotlight\settings.json'
New-Item -ItemType Directory -Force (Split-Path $settings) | Out-Null
Set-Content $settings '{ "appsOnly": false }'

foreach ($mode in 'light', 'dark') {
    Set-ItemProperty $theme AppsUseLightTheme ([int]($mode -eq 'light'))
    # A name that starts with no letter, so it leads the list.
    $first = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) '0spotlight.lnk'
    $link = (New-Object -ComObject WScript.Shell).CreateShortcut($first)
    $link.TargetPath = Join-Path $env:SystemRoot 'System32\notepad.exe'
    $link.Save()
    $process = Start-App
    try {
        Check (Wait-Until { Visible }) "$mode window appears"
        Start-Sleep -Seconds 3
        # A process started by a script may not get the foreground; the hotkey grants it, as for a user.
        Keys '% '
        if (-not (Visible)) { Keys '% ' }
        # The window has one size: the query row and eight result rows.
        Check (Wait-Until { Full-Size }) "$mode window is full size before typing (client height $(Height))"
        Shot "$mode-empty"
        # Each notch of the wheel over the list moves it by one row.
        $at = New-Object Ui.User32+Rect
        $null = [Ui.User32]::GetWindowRect((Window), [ref]$at)
        $null = [Ui.User32]::SetCursorPos($at.Left + 200, $at.Top + 200)
        $before = @(Rows-Shown)
        Check ($before[0] -eq '0spotlight') "$mode file search keeps desktop shortcuts listed (top: $($before[0]))"
        Wheel -120
        Start-Sleep -Seconds 2
        Shot "$mode-wheel"
        Check (@(Rows-Shown)[0] -eq $before[1]) "$mode one notch moves one row (top: $(@(Rows-Shown)[0]))"
        Wheel -120; Wheel -120
        Start-Sleep -Seconds 2
        Check (@(Rows-Shown)[0] -eq $before[3]) "$mode quick notches move a row each (top: $(@(Rows-Shown)[0]))"
        Wheel 120; Wheel 120; Wheel 120
        Start-Sleep -Seconds 2
        Check (@(Rows-Shown)[0] -eq $before[0]) "$mode notches back return to the top (top: $(@(Rows-Shown)[0]))"
        Wheel -120
        Start-Sleep -Seconds 1
        foreach ($step in 1..10) { [System.Windows.Forms.SendKeys]::SendWait('{DOWN}') }
        Start-Sleep -Seconds 1
        Shot "$mode-browse-scrolled"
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
        # A right click on the first result: below the padding and the query row.
        $null = [Ui.User32]::GetWindowRect((Window), [ref]$box)
        $null = [Ui.User32]::SetCursorPos($box.Left + 200, $box.Top + 88)
        [Ui.User32]::mouse_event(0x8, 0, 0, 0, [UIntPtr]::Zero)
        [Ui.User32]::mouse_event(0x10, 0, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Seconds 2
        Shot "$mode-row-menu"
        Keys '{ESC}'
        Check (Visible) "$mode closing the row menu keeps the window"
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
        Keys 'zzqqxx'
        Check (Wait-Until { Says 'No results' }) "$mode no match says so"
        Check (Full-Size) "$mode the window keeps its size with no match (client height $(Height))"
        Shot "$mode-none"
        Keys '^a'
        Keys 'notepad'
        Start-Sleep -Seconds 2
        Shot "$mode-notepad"
        $before = @(Get-Process notepad -ErrorAction SilentlyContinue).Count
        Keys '{ENTER}'
        Check (Wait-Until { @(Get-Process notepad -ErrorAction SilentlyContinue).Count -gt $before }) "$mode Enter opens Notepad"
        Check (Wait-Until { -not (Visible) }) "$mode launch hides the window"
        $history = Join-Path $env:LOCALAPPDATA 'Spotlight\launches.tsv'
        Check (Wait-Until { Test-Path $history }) "$mode launch history is saved"
        if (Test-Path $history) {
            Check (-not (Select-String -Path $history -Pattern 'notepad' -Quiet)) "$mode launch history is encrypted"
        }
        $parents = @(Get-CimInstance Win32_Process -Filter "Name='notepad.exe'" | ForEach-Object {
            (Get-Process -Id $_.ParentProcessId -ErrorAction SilentlyContinue).ProcessName
        })
        Write-Host "Notepad parents: $($parents -join ', '); shell running: $(@(Get-Process explorer -ErrorAction SilentlyContinue).Count)"
        if (Get-Process explorer -ErrorAction SilentlyContinue) {
            Check ($parents -contains 'explorer') "$mode Explorer is the parent of what is launched"
        }
        # CI has UAC off, so running as administrator shows no prompt.
        foreach ($run in @(
                @{ Text = '>notepad'; Key = '{ENTER}'; What = 'a command runs' },
                @{ Text = '>notep{TAB}'; Key = '{ENTER}'; What = 'Tab completes a command' },
                @{ Text = '>notep'; Key = '{ENTER}'; What = 'Enter runs the suggested command' },
                @{ Text = 'notepad'; Key = '+{ENTER}'; What = 'Shift+Enter runs the first result' })) {
            Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process -Force
            Start-Sleep -Seconds 1
            Keys '% '
            Check (Wait-Until { Visible }) "$mode window shows before $($run.Text)"
            Keys $run.Text
            Start-Sleep -Seconds 2
            Shot "$mode-$(if ($run.Key -eq '{ENTER}') { 'command' } else { 'admin' })"
            if ($run.Text.StartsWith('>')) {
                # The glyph in the query row stands for the command: nothing is listed under it.
                Check (-not (Says 'No results')) "$mode a command is not searched"
                Check (Full-Size) "$mode the window keeps its size for a command (client height $(Height))"
            }
            Keys $run.Key
            Check (Wait-Until { Get-Process notepad -ErrorAction SilentlyContinue }) "$mode $($run.What)"
            Check (Wait-Until { -not (Visible) }) "$mode window hides after $($run.Text)"
        }
        # The prefix leaves the box, so Backspace at its start returns what is left to the search.
        Keys '% '
        Check (Wait-Until { Visible }) "$mode window shows for command mode"
        # A search for this says that nothing was found; a command says nothing.
        Keys '>zzqqxx'
        Check (-not (Says 'No results')) "$mode the prefix enters command mode"
        Keys '{HOME}{BACKSPACE}'
        Check (Wait-Until { Says 'No results' }) "$mode Backspace leaves command mode"
        Keys '{HOME}>'
        Check (-not (Says 'No results')) "$mode a prefix before typed text enters command mode"
        Keys '{ESC}'
        Keys '% '
        Keys '>'
        Keys '{ESC}'
        Keys '% '
        Keys 'zzqqxx'
        Check (Wait-Until { Says 'No results' }) "$mode Esc ends command mode"
        Keys '{ESC}'
        # The first item of a result's menu runs it; in the settings menu nothing would start.
        Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process -Force
        Start-Sleep -Seconds 1
        Keys '% '
        Check (Wait-Until { Visible }) "$mode window shows for the row menu"
        Keys 'notepad'
        Start-Sleep -Seconds 2
        $null = [Ui.User32]::GetWindowRect((Window), [ref]$box)
        $null = [Ui.User32]::SetCursorPos($box.Left + 200, $box.Top + 88)
        [Ui.User32]::mouse_event(0x8, 0, 0, 0, [UIntPtr]::Zero)
        [Ui.User32]::mouse_event(0x10, 0, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Seconds 2
        Shot "$mode-admin-menu"
        # The menu opens with its first item focused; an arrow would move off it.
        Keys '{ENTER}'
        Check (Wait-Until { Get-Process notepad -ErrorAction SilentlyContinue }) "$mode the row menu runs the result"
        Check (Wait-Until { -not (Visible) }) "$mode window hides after the row menu"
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
        # A text file is not elevatable, so opening its location is the first item of its menu.
        if (Get-Process explorer -ErrorAction SilentlyContinue) {
            $shell = New-Object -ComObject Shell.Application
            $profileName = Split-Path $env:USERPROFILE -Leaf
            function Folders { @($shell.Windows() | Where-Object { $_.LocationURL -like "*/$profileName" }) }
            $null = [Ui.User32]::GetWindowRect((Window), [ref]$box)
            $null = [Ui.User32]::SetCursorPos($box.Left + 200, $box.Top + 88)
            [Ui.User32]::mouse_event(0x8, 0, 0, 0, [UIntPtr]::Zero)
            [Ui.User32]::mouse_event(0x10, 0, 0, 0, [UIntPtr]::Zero)
            Start-Sleep -Seconds 2
            Shot "$mode-location-menu"
            Keys '{ENTER}'
            Check (Wait-Until { @(Folders).Count -gt 0 }) "$mode the row menu opens the file's folder"
            Shot "$mode-location"
            Folders | ForEach-Object { $_.Quit() }
            Start-Sleep -Seconds 1
            Keys '% '
            Check (Wait-Until { Visible }) "$mode window shows after opening a location"
            Keys 'downloads'
            Start-Sleep -Seconds 3
            Shot "$mode-library"
            Keys '^a'
            Keys 'spotlightprobe'
            Start-Sleep -Seconds 3
        }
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
        Remove-Item $first -Force -ErrorAction SilentlyContinue
    }
}

# Apps above files while typing, as files arrive: every listed row has to be drawn. Runners have
# animations off, which would skip the fades.
& {
    # SPI_GETCLIENTAREAANIMATION and SPI_SETCLIENTAREAANIMATION.
    $hold = [System.Runtime.InteropServices.Marshal]::AllocHGlobal(4)
    $null = [Ui.User32]::SystemParametersInfo(0x1042, 0, $hold, 0)
    $animated = [System.Runtime.InteropServices.Marshal]::ReadInt32($hold)
    [System.Runtime.InteropServices.Marshal]::FreeHGlobal($hold)
    Write-Host "Animations were $animated"
    $null = [Ui.User32]::SystemParametersInfo(0x1043, 0, [IntPtr]1, 2)

    # The names of the rows seen, and those of them with nothing drawn where the text goes.
    function Drawn {
        $type = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ControlTypeProperty), ([System.Windows.Automation.ControlType]::ListItem)
        $items = [System.Windows.Automation.AutomationElement]::FromHandle((Window)).FindAll([System.Windows.Automation.TreeScope]::Descendants, $type)
        $window = New-Object Ui.User32+Rect
        $null = [Ui.User32]::GetWindowRect((Window), [ref]$window)
        $names = @(); $blank = @()
        foreach ($item in $items) {
            $r = $item.Current.BoundingRectangle
            if ($r.IsEmpty -or $r.Top -lt $window.Top + 60 -or $r.Bottom -gt $window.Bottom) { continue }
            $row = New-Object System.Drawing.Bitmap ([int]$r.Width), ([int]$r.Height)
            $graphics = [System.Drawing.Graphics]::FromImage($row)
            $graphics.CopyFromScreen([int]$r.Left, [int]$r.Top, 0, 0, $row.Size)
            $back = $row.GetPixel($row.Width - 10, [int]($row.Height / 2))
            $ink = 0
            for ($x = 90; $x -lt 300; $x += 1) {
                for ($y = 6; $y -lt $row.Height - 6; $y += 2) {
                    if ([Math]::Abs($row.GetPixel($x, $y).GetBrightness() - $back.GetBrightness()) -gt 0.25) { $ink++ }
                }
            }
            $graphics.Dispose(); $row.Dispose()
            $names += $item.Current.Name
            if ($ink -lt 20) { $blank += $item.Current.Name }
        }
        @{ Names = $names; Blank = $blank }
    }
    function Type-Slowly([string]$text, [int]$pause) {
        foreach ($key in $text.ToCharArray()) {
            [System.Windows.Forms.SendKeys]::SendWait([string]$key)
            Start-Sleep -Milliseconds $pause
        }
    }

    $probes = 1..6 | ForEach-Object { Join-Path $env:USERPROFILE "remove probe $_.txt" }
    $probes | ForEach-Object { Set-Content $_ 'probe' }
    Set-Content $settings '{ "appsOnly": false }'
    Set-ItemProperty $theme AppsUseLightTheme 0
    $process = Start-App
    try {
        Check (Wait-Until { Visible }) "window shows for the drawn rows check"
        Start-Sleep -Seconds 3
        Keys '% '
        if (-not (Visible)) { Keys '% ' }
        $null = [Ui.User32]::SetCursorPos(5, 5)
        $bad = @(); $files = 0; $trial = 0
        foreach ($pause in 0, 30, 60, 90, 120, 200, 400) {
            foreach ($way in 'typed', 'erased', 'reshown') {
                $trial++
                if ($way -eq 'reshown') { Keys '{ESC}'; Keys '% ' } else { Keys '^a{BACKSPACE}' }
                Type-Slowly 'remove pr' $pause
                if ($way -eq 'erased') {
                    Start-Sleep -Seconds 1
                    foreach ($n in 1..3) { [System.Windows.Forms.SendKeys]::SendWait('{BACKSPACE}'); Start-Sleep -Milliseconds $pause }
                    Type-Slowly ' pr' $pause
                }
                Start-Sleep -Seconds 2
                $seen = Drawn
                $files += @($seen.Names | Where-Object { $_ -like 'remove probe*' }).Count
                Write-Host "Trial $trial ($way, $pause ms): $($seen.Names.Count) rows, blank: $($seen.Blank -join ', ')"
                if ($seen.Blank.Count) {
                    if (-not $bad.Count) { Shot 'blank-rows' }
                    $bad += $trial
                }
                if ($trial -eq 1) { Shot 'mixed' }
            }
        }
        Check ($files -gt 0) "files are listed under apps ($files)"
        Check (-not $bad.Count) "every listed row is drawn (blank in trials: $($bad -join ', '))"
    }
    finally {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
        $probes | Remove-Item -Force -ErrorAction SilentlyContinue
        $null = [Ui.User32]::SystemParametersInfo(0x1043, 0, [IntPtr]$animated, 2)
    }
}

# Only apps, the default: no indexer, and shortcuts are found without it.
& {
    Remove-Item $settings -Force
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

        # A result is saved from its menu and pinned above the app list.
        Start-Sleep -Seconds 1
        Keys '% '
        Keys 'spotlightshortcut'
        Start-Sleep -Seconds 2
        $box = New-Object Ui.User32+Rect
        $null = [Ui.User32]::GetWindowRect((Window), [ref]$box)
        $null = [Ui.User32]::SetCursorPos($box.Left + 200, $box.Top + 88)
        [Ui.User32]::mouse_event(0x8, 0, 0, 0, [UIntPtr]::Zero)
        [Ui.User32]::mouse_event(0x10, 0, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Seconds 2
        Shot 'save-menu'
        Keys '{UP}{ENTER}'
        $saved = Join-Path $env:LOCALAPPDATA 'Spotlight\saved.dat'
        Check (Wait-Until { Test-Path $saved }) "a result is saved"
        Keys '{ESC}'
        Keys '% '
        Start-Sleep -Seconds 2
        Shot 'pinned'
        $rows = @(Rows-Shown)
        Check (($rows[0..2] -join '|') -eq 'Pinned|spotlightshortcut|All') "what was saved is pinned (top: $($rows[0..2] -join ', '))"
        # Enter opens the pinned item: the heading above it is never selected.
        Keys '{ENTER}'
        Check (Wait-Until { Get-Process notepad -ErrorAction SilentlyContinue }) "Enter opens the first pinned item"
        Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process -Force

        # The item above the last of the query row's menu lists only pinned, desktop and Start menu apps.
        Start-Sleep -Seconds 1
        Keys '% '
        Check (Wait-Until { Visible }) "window shows for user apps only"
        $box = New-Object Ui.User32+Rect
        $null = [Ui.User32]::GetWindowRect((Window), [ref]$box)
        $null = [Ui.User32]::SetCursorPos($box.Left + 200, $box.Top + 36)
        [Ui.User32]::mouse_event(0x8, 0, 0, 0, [UIntPtr]::Zero)
        [Ui.User32]::mouse_event(0x10, 0, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Seconds 2
        Shot 'user-apps-menu'
        # Up reaches the last item whether or not the first one already has the focus; one more, the one above.
        Keys '{UP}{UP}{ENTER}'
        Check (Wait-Until { (Test-Path $settings) -and (Get-Content $settings -Raw) -match '"userAppsOnly": true' }) "user apps only is saved"
        Start-Sleep -Seconds 3
        Shot 'user-apps-list'
        Check (@(Rows-Shown)[0] -eq 'Pinned') "user apps only keeps the pinned list"
        Keys 'spotlightshortcut'
        Start-Sleep -Seconds 2
        Shot 'user-apps-search'
        Keys '{ENTER}'
        Check (Wait-Until { Get-Process notepad -ErrorAction SilentlyContinue }) "user apps only opens a desktop shortcut"
        Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process -Force
        $icons = Join-Path $env:LOCALAPPDATA 'Spotlight\icons.dat'
        Check (Wait-Until { Test-Path $icons } 60) "icons are stored"

        # With the most used on top, what was opened above leads the list once it is no longer saved.
        Stop-Process -Id $process.Id -Force
        $process.WaitForExit()
        Remove-Item $saved -Force
        Set-Content $settings '{ "mostUsedFirst": true }'
        $process = Start-App
        Check (Wait-Until { Visible }) "window shows with the most used on top"
        Start-Sleep -Seconds 3
        Keys '% '
        if (-not (Visible)) { Keys '% ' }
        Start-Sleep -Seconds 2
        Shot 'most-used'
        $rows = @(Rows-Shown)
        Check ($rows[0] -eq 'Most used' -and $rows -contains 'spotlightshortcut') "the most used lead the list (top: $($rows[0..2] -join ', '))"
    }
    finally {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
        Remove-Item $shortcut -Force -ErrorAction SilentlyContinue
    }
}

# The Windows key opens the window only when chosen, and only when tapped on its own.
& {
    Set-Content $settings '{ "opensWithWinKey": true }'
    $process = Start-Process $App -ArgumentList '--background' -PassThru
    try {
        Start-Sleep -Seconds 5
        Keys '% '
        Check (-not (Visible)) "Alt+Space does nothing while the Windows key opens the window"
        Tap-Win
        Check (Wait-Until { Visible }) "a Windows key tap shows the window"
        Shot 'win-key'
        Tap-Win
        Check (Wait-Until { -not (Visible) }) "a second tap hides it"
        # Win with F24, which nothing is bound to.
        Key 0x5B 1; Key 0x87 0; Key 0x87 2; Key 0x5B 3
        Start-Sleep -Seconds 2
        Check (-not (Visible)) "a Windows key combination leaves the window hidden"
    }
    finally {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
        Remove-Item $settings -Force -ErrorAction SilentlyContinue
    }
}

if ($failures) { Write-Host "UI check failed: $($failures -join '; ')"; exit 1 }
