# CLAUDE.md: Spotlight

## 0. Progress
Current stage: **7. Harden** - open: manual checks (stages 3, 5, 8), 30 ms keystroke target

- [x] Stage 0 - Scaffold
- [x] Stage 1 - Core
- [x] Stage 2 - Contracts
- [ ] Stage 3 - App: programs only
- [x] Stage 4 - Indexer: scan
- [ ] Stage 5 - IPC
- [x] Stage 6 - Live index
- [ ] Stage 7 - Harden
- [ ] Stage 8 - Icons, launch, layout fixes

Rules
- Tick - only after verification
- Stage gate - must pass before next stage
- `Current stage` line - update with each tick

## 1. Project
**Goal:** hotkey → type → Enter. Programs rank above files.

- Spotlight - local search launcher for Windows 11
- Stack - C#, WinUI 3

**In scope**
- Search - installed programs; files and folders on local NTFS volumes
- Open - selected result
- Window - one, top-center
- Tray icon - click opens; menu: Quit only
- Context menu (right-click) - start at sign-in, apps only, hotkey
- Releases - MSIX

**Out of scope (do not add)**
- Network - web search, network drives, cloud queries, telemetry
- Features - file content search, calculator, conversions, dictionary, clipboard history
- Extras - plugins, settings UI, themes, previews, auto-update (context menu is not a settings UI)
- System - Windows service, kernel driver (the on-demand indexer task of section 5 is the only scheduled task)

## 2. Solution priority
**Goal:** minimum custom code.

1. Platform API - .NET BCL, Windows App SDK, WinRT, Win32 via CsWin32
2. NuGet package - maintained only
3. Custom code - last resort

- Before custom code - record rejected options in `docs/decisions.md`
- Package acceptance - stable release, permissive license, wide adoption
- Elevated process - Microsoft packages only; exceptions need user approval
- Approved exception (2026-12-29) - `StreamJsonRpc` + transitive dependencies

## 3. Stack (checked 2026-12-29)
**Goal:** pinned, stable toolchain.

| Item | Version | Use |
|---|---|---|
| .NET SDK / C# | 11.0.1 SDK line / C# 15 | STS; support ends 2028-11-14, same date as .NET 10 LTS |
| Microsoft.WindowsAppSDK | 2.7.2 | WinUI 3 |
| Microsoft.Windows.CsWin32 | 0.3.382 | all Win32 P/Invoke and COM |
| CommunityToolkit.Mvvm | 8.4.2 | view models |
| StreamJsonRpc | 2.26.154 | UI ↔ indexer over named pipe |
| Microsoft.Extensions.Hosting | match .NET runtime | DI, logging |
| xunit.v3 | latest stable | tests |
| BenchmarkDotNet | latest stable | benchmarks |

- TFM - `net11.0-windows10.0.26100.0`; minimum OS `10.0.22000.0`
- Platforms - x64 only (arm64 dropped by the owner, 2026-12-29)
- Distribution - self-contained MSIX, unsigned (`Add-AppxPackage -AllowUnsigned`), chosen by the owner 2026-12-29; unpackaged build stays for development and CI
- Packages - central management, exact pins, no preview or experimental
- At scaffold - verify versions on nuget.org and WinUI build on .NET 11; if blocked: .NET 10, record reason

## 3a. Native AOT (Microsoft docs, checked 2026-12-28)
**Goal:** AOT publish, zero trim and AOT warnings.

| Project | Setting | Status |
|---|---|---|
| Spotlight.Indexer | `PublishAot=true` | required |
| Spotlight.Core, Contracts | `IsAotCompatible=true` | required |
| Spotlight.App | `PublishAot=true` | supported since Windows App SDK 1.6; keep only if gate passes |
| Tests, Benchmarks | JIT | no AOT publish |

**All shipped projects**
- `UnconditionalSuppressMessage` - only with recorded reason
- Forbidden - `Reflection.Emit`, runtime assembly loading, `[ComImport]`, built-in COM
- P/Invoke - CsWin32 only, no hand-written `[DllImport]` / `[LibraryImport]`; `CsWin32RunAsBuildTask=true`, `DisableRuntimeMarshalling=true`, `AllowUnsafeBlocks=true`
- COM (AppsFolder, shell items) - CsWin32-generated `[GeneratedComInterface]`; `NativeMethods.json`: `comInterop.useComSourceGenerators=true`; no hand-written interfaces

**IPC (StreamJsonRpc: only partially AOT safe)**
- Transport - `NerdbankMessagePackFormatter` + `LengthHeaderMessageHandler`
- `JsonMessageFormatter`, `MessagePackFormatter` - never
- Contract - `[JsonRpcContract]` interface; PolyType shape for every parameter and return type
- `EnableStreamJsonRpcInterceptors=true` - wherever `JsonRpc.Attach` is used
- Server target - register through source-generated metadata, not reflection

**App**
- Binding - `x:Bind` only; unavoidable `{Binding}`: `partial` class + `[WinRT.GeneratedBindableCustomProperty]`
- `[ObservableProperty]` - partial properties, not fields
- `PublishAot` - set in project file, not only on command line

**App gate** (published x64 build)
- Hotkey, app enumeration, search, launch, elevation, IPC - all pass
- Stability - 1,000 show/search/hide cycles, no crash or hang
- Gate failure - App only: `PublishAot=false`, `PublishReadyToRun=true`; record reason in `docs/decisions.md`

**Build machine** - Visual Studio "Desktop development with C++" workload

**References**
- https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/
- https://learn.microsoft.com/en-us/windows/apps/develop/interop/call-win32-apis
- https://microsoft.github.io/CsWin32/docs/getting-started.html
- https://microsoft.github.io/vs-streamjsonrpc/docs/nativeAOT.html

## 3b. Type creation and JIT
**Goal:** no JIT dependency in shipped binaries.

"Verify" = unconfirmed by docs; prove by publish.

| Component | Type creation | Needs JIT | Rule |
|---|---|---|---|
| DI / Generic Host | reflection over constructors | no | explicit registration; no assembly scanning; no open generics over value types |
| XAML views, controls | generated XAML metadata | no (verify) | no `XamlReader.Load`, no type lookup by string |
| Binding | `x:Bind` generated code | no | section 3a for `{Binding}` |
| CommunityToolkit.Mvvm | source generator | no (verify) | partial properties, `[RelayCommand]` |
| WinRT APIs | C#/WinRT projections | no (verify) | zero CsWinRT AOT warnings |
| Win32 COM | CsWin32 → `ComWrappers` source generator | no | no `Activator.CreateInstance` on COM types |
| RPC client proxy | **default: runtime emit** | **yes by default** | interceptors required (3a) |
| RPC server target | default: reflection | no, but trim unsafe | source-generated metadata |
| RPC serialization | PolyType shapes | no | shape for every type |
| Index snapshot | hand-written binary reader/writer | no | versioned header; no serializer |
| Logging | `ILogger` | no (verify) | code configuration only; no reflection binding |
| Matching, ranking | static generics | no | no `dynamic`, no `Expression.Compile` |
| xunit, BenchmarkDotNet | runtime discovery / codegen | yes | dev only, never shipped |

Forbidden in shipped code - `Type.GetType(string)`, `Assembly.Load*`, `MakeGenericType`, `MakeGenericMethod`, `Reflection.Emit`, `dynamic`

## 3c. Locale
**Goal:** en-US resources only.

- UI language - en-US; no other `.resw`, `.resx` or translated strings
- `Directory.Build.props` - `<NeutralLanguage>en-US</NeutralLanguage>`, `<SatelliteResourceLanguages>en-US</SatelliteResourceLanguages>`
- App project - `<DefaultLanguage>en-US</DefaultLanguage>`
- `Directory.Build.targets` - remove other `.mui` folders after publish (self-contained Windows App SDK still copies them):
```xml
<Target Name="KeepEnUsOnly" AfterTargets="Publish">
  <ItemGroup>
    <OtherMui Include="$(PublishDir)**\*.mui" Exclude="$(PublishDir)en-us\**\*.mui" />
  </ItemGroup>
  <Delete Files="@(OtherMui)" />
  <RemoveDir Directories="@(OtherMui->'%(RootDir)%(Directory)')" />
</Target>
```
- Gate - no language folder except `en-us` in output; app starts on non-English Windows
- File and app names - any language searchable; no restriction on matching or input

## 4. Structure
**Goal:** UI, indexer, pure logic and contract kept separate.

```
Spotlight.slnx
.github/workflows/ci.yml
Directory.Build.props        # nullable, warnings as errors, analyzers
Directory.Build.targets      # en-US trim
Directory.Packages.props
global.json
CLAUDE.md
docs/decisions.md
src/
  Spotlight.App/                # WinUI 3, standard user
    Window/                  # placement, show/hide, backdrop
    Hotkey/
    Apps/                    # AppsFolder enumeration
    Search/                  # merge app + file results
    Launch/
    Styles/                  # metrics, glyphs, transitions
    Strings/en-US/
    Controls/DotsIndicator   # indexing only
    ViewModels/  Views/
  Spotlight.Indexer/            # elevated helper, no UI
    Ntfs/                    # MFT enumeration, USN journal
    Index/                   # in-memory store, snapshot
    Ipc/                     # pipe server, ACL
  Spotlight.Core/               # pure C#, no Windows UI, no P/Invoke
    Matching/  Ranking/  Models/  Options/  Abstractions/
  Spotlight.Contracts/          # RPC interface, DTOs, protocol version
tests/
  Spotlight.Core.Tests/
  Spotlight.Indexer.Tests/
  Spotlight.Benchmarks/         # BenchmarkDotNet
```

Dependencies
- App → Core, Contracts
- Indexer → Core, Contracts
- Core → none

## 5. Processes
**Goal:** only the indexer elevated.

**App (medium integrity)**
- Instance - single (`AppInstance`)
- Indexer start - on demand: first file search while apps only is off; never at app start
- Task present - run it; no UAC prompt
- Task absent - one UAC prompt (`ShellExecuteEx` verb `runas`) registers it
- UAC declined (`WIN32_ERROR.ERROR_CANCELLED`, 1223) - program search still works; one row "File search needs admin. Enter to retry."
- Launch - all results, through the Explorer shell (`IShellDispatch2.ShellExecute`); parent is `explorer.exe`, so programs outlive the App; App never elevated
- No Explorer shell running - direct `ShellExecuteEx`

**Indexer (administrator)**
- Manifest - `requireAdministrator`
- Hosting - no service; one scheduled task per user: highest privileges, interactive token, no trigger
- Task target - indexer under Program Files (incl. `WindowsApps`) only; elsewhere: UAC prompt per start, no task; register again when the path changes (MSIX update)
- Task arguments - none that the caller chooses; pipe name derived from the user SID
- Accounts - administrators only; standard users get no file search
- Lifetime - exits after 5 min without a request, or with the App
- Removal - MSIX uninstall leaves the task; `packaging/README.md` gives the delete command
- Commands - never launches files; no write, delete or execute on user files

**Apps only (context menu toggle, default off)**
- On - indexer not started; no files or folders
- Sources - AppsFolder, taskbar pins, Start menu folders (user, all users), desktop (user, public), Quick Launch
- Entries - `.exe`, `.lnk`, `.appref-ms`, `.url` with a launcher scheme (`steam:`, `com.epicgames.launcher:`, `uplay:`, `origin2:`, `battlenet:`; list in options)
- Folders - known-folder APIs; read by the App, no NTFS crawl

**IPC**
- Named pipe - ACL = SID of App user (passed at start; admin account may differ)
- Client check - process ID (`GetNamedPipeClientProcessId`) and image path (`OpenProcess`, `QueryFullProcessImageName`), via CsWin32; filter, not a security boundary
- Pipe creation - `PipeOptions.FirstPipeInstance`; name taken → exit
- Server check (before first request) - image path of the process behind CsWin32 `GetNamedPipeServerProcessId` = the installed indexer; mismatch → disconnect, no file results
- Methods - `Search(query, limit, ct)`, `GetStatus()`, `Shutdown()`
- Keystroke - cancels previous search

**Security**
- Indexer binaries - admin-writable directory only
- Snapshot - `%ProgramData%\Spotlight`, ACL: administrators only
- File names - sensitive; no queries or paths logged at default level
- Known risk - same-user processes passing the filter can read file names across the volume, and can start the task without a prompt

## 6. Indexing ("Everything" technique)
**Goal:** fast name index from NTFS metadata.

Everything: closed source. Reimplement the technique; copy no code.

1. Volume - CsWin32 `CreateFile` on the `\\.\C:` form for each fixed NTFS volume
2. Journal - `DeviceIoControl` + `FSCTL_QUERY_USN_JOURNAL`; if absent: `FSCTL_CREATE_USN_JOURNAL`
3. Position - store journal ID and next USN **before** scan
4. Full scan - `FSCTL_ENUM_USN_DATA` → record ID, parent ID, name, attributes
5. Paths - resolve lazily from parent chain; unknown root parent = volume root
6. Changes - tail with `FSCTL_READ_USN_JOURNAL` (create, delete, rename, move)
7. Snapshot - persist atomically; on start: load, replay journal
8. Journal ID changed or entries purged - rescan that volume

**Rules**
- NTFS crawl with `Directory.EnumerateFiles` - forbidden
- Storage - names in one contiguous UTF-16 buffer; records as structs; no string per file
- Concurrency - readers never block on writers
- Non-NTFS volumes (incl. ReFS) - skip, report in status
- Hard links - one name acceptable
- Index content - names only; no size, dates or content

## 7. Search and ranking
**Goal:** deterministic order, apps first.

- Program source (App) - `FOLDERID_AppsFolder` via CsWin32 Shell COM; Win32 and Store apps; refresh on show if older than 60 s
- Matching - `OrdinalIgnoreCase`, vectorized BCL `Span` search
- Path matching - only when query contains `\`

**Sort key, in order**
1. Category
   - 0: installed app
   - 1: loose program (`.exe .msi .bat .cmd`) and launcher shortcut (`.lnk .url .appref-ms`)
   - 2: folder
   - 3: file
2. Noise flag - normal before noisy (`Windows\WinSxS`, `Temp`, `$Recycle.Bin`, `node_modules`, uninstallers); shortcuts under `Windows\Recent` rank as files
3. Match - exact > prefix > word start / acronym > substring > subsequence (category 0 only)
4. Frecency - local launch count with time decay
5. Name - shorter first
6. Path - shallower first
7. Path - ordinal

**Invariants (test each)**
- Matching app - always above every file, regardless of score or frecency
- Same input - same order
- Shortcut or executable already represented by an app - removed
- App results - render first; file results append below, selection never moves
- Top-N - bounded heap; full match set never sorted

## 8. UI
**Goal:** quiet, aligned, keyboard-only flow.

**Window**
- Style - borderless, always on top, hidden from taskbar and Alt+Tab
- Position - monitor under cursor; horizontally centered; top at 18% of work area
- Size - width 680 DIP; height follows results; max 8 rows
- DPI - correct per monitor
- Backdrop - `DesktopAcrylicBackdrop`; follows system light/dark and high contrast

**Keys**
| Key | Action |
|---|---|
| Alt+Space (fallback Ctrl+Alt+Space) | toggle |
| Up / Down | select |
| Enter | open |
| Esc / focus loss | hide, clear query |
| Ctrl+Q | quit App and Indexer |

**Fonts and glyphs**
- Text - Segoe UI Variable
- Icons - Segoe Fluent Icons via `FontIcon` / `SymbolThemeFontFamily`
- Result icon, second column - real Windows Shell icon (`IShellItemImageFactory`, `SIIGBF_ICONONLY`); loaded off the UI thread, cached, no layout shift
- Type glyph, first column - glyph by category and file type; replaces the text type label
- Right column - empty
- App and tray icon - magnifier matching the query glyph, `.ico` at 16, 20, 24, 32, 40, 48, 64, 256 px; source: Fluent UI System Icons (MIT)
- Forbidden - content thumbnails, emoji, third-party fonts; bitmap icons other than the two above

**Motion and progress**
- `DotsIndicator` - indexing only, beside the text "Indexing"
- Frames - text only, 400 ms: `""` `.` `..` `...`, then the third dot blinks (`..` `...`) until done
- No XAML or Composition animation on the dots
- No other waiting state shows progress
- Forbidden - `ProgressRing`, `ProgressBar`, spinners, shimmer, entrance slides, bounce
- System animations off (CsWin32 `SystemParametersInfo`, `SPI_GETCLIENTAREAANIMATION`) - static `...`
- Layout - no shift; timers stopped while hidden
- Screen readers - status name ("Indexing"), not dots

**Alignment**
- Grid - 4 px; every size and gap a multiple of 4
- `Styles/Metrics.xaml` - single source for spacing, sizes, radius, durations; no literals in views

| Element | Value (DIP) |
|---|---|
| Window padding | 8 |
| Query row height | 56 |
| Result row height | 48, fixed |
| Row horizontal padding | 12 |
| Glyph column | 32 wide, 20 glyph, centered |
| Glyph to text gap | 12 |
| Icon column | 32 wide, 20 icon, centered |
| Right column (dots) | 32 wide, centered |

- Vertical axis - shared by query glyph and result type glyphs
- Query text - starts in the icon column, next to the magnifier
- Title, subtitle - one line each, vertically centered as a pair
- Long names - trim end; long paths - trim middle
- Type ramp, colors, corner radius - WinUI theme resources
- `UseLayoutRounding=true`
- Selection highlight, scrollbar - never shift content

**Animation**
Platform transitions first (`ThemeTransition`, Composition implicit animations).

| Case | Animation | ms |
|---|---|---|
| Window show | fade in | 120 |
| Window hide | fade out | 80 |
| First results after empty query | fade in | 120 |
| Results change while typing: kept row | move to new position | 100 |
| Results change: new row | fade in | 100 |
| Results change: removed row | fade out | 80 |
| Late file results | fade in below apps | 120 |
| Selection change | highlight cross-fade | 80 |
| App list refreshed | same row rules; no full reload | 100 |
| Empty or error row | fade in | 120 |
| Launch | window fade out | — |

- Result collection - update in place by stable item ID; never clear and refill
- Unchanged rows - no animation
- New keystroke - cancel running transitions, start from current values, no queue
- Input, selection, Enter - never delayed by animation
- Window height - one resize per result set; grow before fade in, shrink after fade out; top edge and width fixed
- Easing - decelerate in, accelerate out; no bounce, overshoot, scale or stagger
- System animations off - all changes instant

**Visual check**
- Screenshots - 100%, 150%, 200% scale; light, dark, high contrast
- Recording of fast typing - no flicker or jump

## 9. Performance targets
**Goal:** instant response.

| Metric | Target |
|---|---|
| Hotkey → visible | < 100 ms |
| Keystroke → results, 1M entries, p95 | < 30 ms |
| Initial scan, 1M entries, SSD | < 15 s |
| Indexer memory, 1M entries | < 250 MB |
| Idle CPU | ~0% |

## 10. Code rules
**Goal:** safe, non-blocking code.

- I/O - async with `CancellationToken`; no blocking on UI thread
- P/Invoke - CsWin32 only (`NativeMethods.txt`)
- Handles - `SafeHandle` for every one
- Pattern - MVVM; code-behind for view behavior only
- Abstractions - section 10a only
- Features - section 1 only

## 10a. No hardcoding, easy extension
**Goal:** new feature = new class or data entry + one registration line.

Values in this file - defaults, not literals to scatter.

| Concern | Single source |
|---|---|
| Hotkeys, limits, delays, scan and noise settings | typed options classes; defaults overridable in `appsettings.json` |
| Noise paths, executable extensions | lists in options |
| Categories (order, glyph, label) | one `CategoryCatalog` |
| Result sources | `ISearchSource` (apps, files) |
| Sort criteria | ordered list of `IRankingCriterion` |
| Result actions | `IResultAction` (open) |
| Keys → commands | one key map table |
| Sizes, spacing, durations | `Styles/Metrics.xaml` |
| Glyphs | `Styles/Glyphs.xaml` |
| UI text | `Strings/en-US/Resources.resw` |
| Paths | known-folder APIs; never literal drive or user paths |
| Volumes | enumerated at runtime; never assume `C:` |
| Pipe name, protocol version | `Contracts` |
| Versions | `Directory.Packages.props`, `global.json` |

**Rules**
- Magic numbers and strings - none in logic or views; exempt: `0`, `1`, Win32 constants from CsWin32
- Sources, criteria, actions - explicit DI registration; no reflection scanning (3b)
- Configuration binding - source generator (`EnableConfigurationBindingGenerator=true`)
- Invalid or missing configuration - default, log once
- Elevated indexer configuration - install folder only, never user-writable paths
- Extension points - listed above only; no plugin loading, no settings UI

## 10b. Win32 map (all via CsWin32)
**Goal:** one list of native calls. Names go in `NativeMethods.txt` of the project that calls them.

| Thing | Project | CsWin32 names |
|---|---|---|
| Volumes | Indexer | `GetLogicalDrives`, `GetDriveType`, `GetVolumeInformation` |
| Volume access | Indexer | `CreateFile`, `DeviceIoControl` |
| USN control codes | Indexer | `FSCTL_QUERY_USN_JOURNAL`, `FSCTL_CREATE_USN_JOURNAL`, `FSCTL_ENUM_USN_DATA`, `FSCTL_READ_USN_JOURNAL` |
| USN structs | Indexer | `USN_JOURNAL_DATA_V0`, `CREATE_USN_JOURNAL_DATA`, `MFT_ENUM_DATA_V0`, `READ_USN_JOURNAL_DATA_V0`, `USN_RECORD_V2` |
| Pipe client check | Indexer | `GetNamedPipeClientProcessId`, `OpenProcess`, `QueryFullProcessImageName` |
| Pipe server check | App | `GetNamedPipeServerProcessId` |
| Elevation, launch | App | `ShellExecuteEx`, `WIN32_ERROR` |
| Launch through Explorer | App | `IShellWindows`, `IShellBrowser`, `IShellView`, `IShellFolderViewDual`, `IShellDispatch2` |
| Result icons | App | `IShellItemImageFactory`, `SHCreateItemFromParsingName`, `DeleteObject` |
| Tray icon | App | `Shell_NotifyIcon`, `NOTIFYICONDATAW`, `LoadImage`, `TrackPopupMenuEx` |
| Window frame | App | `WM_NCCALCSIZE`, `SetWindowPos`, `DwmSetWindowAttribute`, `DWMWA_COLOR_NONE` |
| App enumeration | App | `SHGetKnownFolderItem`, `FOLDERID_AppsFolder`, `IShellItem`, `IEnumShellItems`, `BHID_EnumItems` |
| Global hotkey | App | `RegisterHotKey`, `UnregisterHotKey`, `WM_HOTKEY`, `SetWindowSubclass`, `DefSubclassProc`, `RemoveWindowSubclass` |
| Animation setting | App | `SystemParametersInfo` |

**Not CsWin32**
- Pipe creation, ACL, `FirstPipeInstance` - .NET BCL
- CI smoke test (11a) - PowerShell `Add-Type` with `[DllImport]`; CsWin32 needs a C# build

## 11. Commands
```
dotnet restore
dotnet build Spotlight.slnx -p:Platform=x64
dotnet test --project tests/Spotlight.Core.Tests
dotnet publish src/Spotlight.Indexer -c Release -r win-x64
dotnet publish src/Spotlight.App -c Release -r win-x64
dotnet run -c Release --project tests/Spotlight.Benchmarks
```
- Indexer integration tests - elevated terminal required; skip otherwise

## 11a. CI (GitHub Actions)
**Goal:** test, publish and smoke-run x64 on every change.

File - `.github/workflows/ci.yml`
```yaml
name: ci
on:
  push:
    branches: [main]
  pull_request:
  workflow_dispatch:

permissions:
  contents: read

concurrency:
  group: ci-${{ github.ref }}
  cancel-in-progress: true

jobs:
  build:
    runs-on: windows-2025
    timeout-minutes: 30
    steps:
      - uses: actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1 # v7
      - uses: actions/setup-dotnet@0f4a354dd5547a28c70b7853dbd95d5b67886e73 # v6
        with:
          global-json-file: global.json
      - name: Test
        run: |
          dotnet test --project tests/Spotlight.Core.Tests -c Release
          dotnet test --project tests/Spotlight.Indexer.Tests -c Release
      - name: Build benchmarks
        run: dotnet build tests/Spotlight.Benchmarks -c Release
      - name: Publish indexer
        run: dotnet publish src/Spotlight.Indexer -c Release -r win-x64 -o out/indexer
      - name: Publish app
        run: dotnet publish src/Spotlight.App -c Release -r win-x64 -p:Platform=x64 -o out/app
      - name: Put the indexer beside the app
        run: Copy-Item out/indexer/Spotlight.Indexer.exe out/app/
      - name: Run published binaries
        shell: pwsh
        run: |
          out/indexer/Spotlight.Indexer.exe --scan | Write-Host
          if ($LASTEXITCODE -ne 0) { exit 1 }
          $app = Start-Process out/app/Spotlight.App.exe -PassThru
          Add-Type -Namespace Smoke -Name User32 -MemberDefinition @'
          [DllImport("user32.dll", CharSet = CharSet.Unicode)]
          public static extern IntPtr FindWindow(string className, string title);
          [DllImport("user32.dll")]
          public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
          [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
          [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Rect rect);
          [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr window, out Rect rect);
          [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr window);
          [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
          public struct Rect { public int Left, Top, Right, Bottom; }
          '@
          try {
            $deadline = (Get-Date).AddSeconds(30)
            do {
              Start-Sleep -Milliseconds 500
              $window = [Smoke.User32]::FindWindow([NullString]::Value, 'Spotlight')
              $visible = $window -ne [IntPtr]::Zero -and [Smoke.User32]::IsWindowVisible($window)
            } until ($visible -or $app.HasExited -or (Get-Date) -gt $deadline)
            if (-not $visible -or $app.HasExited) { Write-Host 'No search window'; exit 1 }

            $owner = 0
            $null = [Smoke.User32]::GetWindowThreadProcessId($window, [ref]$owner)
            $rect = New-Object Smoke.User32+Rect
            $null = [Smoke.User32]::GetWindowRect($window, [ref]$rect)
            $client = New-Object Smoke.User32+Rect
            $null = [Smoke.User32]::GetClientRect($window, [ref]$client)
            $scale = [Smoke.User32]::GetDpiForWindow($window) / 96
            $screen = [Smoke.User32]::GetSystemMetrics(0)
            Write-Host "Window: $($rect.Left),$($rect.Top) to $($rect.Right),$($rect.Bottom), screen width $screen"
            if ($owner -ne $app.Id) { Write-Host 'Window of another process'; exit 1 }
            if ([Math]::Abs($client.Right - 680 * $scale) -gt 1) { Write-Host 'Wrong width'; exit 1 }
            if ([Math]::Abs($client.Bottom - 72 * $scale) -gt 1) { Write-Host 'Wrong height'; exit 1 }
            if ([Math]::Abs($rect.Left + $rect.Right - $screen) -gt 1) { Write-Host 'Not centered'; exit 1 }

            $second = Start-Process out/app/Spotlight.App.exe -PassThru
            $null = $second.Handle
            if (-not $second.WaitForExit(30000)) {
              Stop-Process -Id $second.Id
              Write-Host 'Second instance did not exit'
              exit 1
            }
            if ($second.ExitCode -ne 0) { Write-Host "Second instance: $($second.ExitCode)"; exit 1 }
            if ($app.HasExited) { Write-Host 'First instance exited'; exit 1 }
          } finally {
            if (-not $app.HasExited) { Stop-Process -Id $app.Id }
          }
      - name: Stability run
        if: github.event_name == 'workflow_dispatch'
        shell: pwsh
        run: .github/scripts/stress-check.ps1
      - name: Check locales
        shell: pwsh
        run: |
          $bad = Get-ChildItem out -Recurse -Include *.mui,*.resources.dll |
            Where-Object { $_.Directory.Name -notin 'en-us', 'app', 'indexer' }
          if ($bad) { $bad.FullName; exit 1 }
      - uses: actions/upload-artifact@cf430e030ddbb5b0abf93d22962f4752f3646cd9 # v7
        with:
          name: spotlight-x64
          path: out/
          if-no-files-found: error
```
- Release - push to `main`, after the build passes: GitHub release `v1.0.<run number>`, one asset `Spotlight.msix`; only this job has `contents: write`
- Warnings - errors (`Directory.Build.props`)
- UI script - `.github/scripts/ui-check.ps1` drives hotkey, search, launch, quit; screenshots in the artifact
- UAC prompts, visuals at 150%/200% and high contrast - manual check
- Benchmarks - built in CI, not run
- MSIX - packed, installed unsigned and driven by the UI check on every run
- Stability run - `.github/scripts/stress-check.ps1`, manual workflow runs only
- Actions - pin to commit SHAs at scaffold

## 12. Write order
**Goal:** top to bottom; gate before next stage.

### Stage 0 - Scaffold
- [x] Root files - create `global.json`, `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props`, `Spotlight.slnx`, `.github/workflows/ci.yml`
- [x] Projects - create all `src` and test projects (section 4) with AOT settings
- [x] `docs/decisions.md` - create
- [x] Spike - window, one COM call, one RPC round trip
- [x] **Gate** - AOT publish runs, zero warnings

### Stage 1 - Core (test first)
- [x] `Models/` - SearchItem, Category, MatchKind
- [x] `Options/`, `Abstractions/`, CategoryCatalog - create
- [x] `Matching/` - Matcher
- [x] `Ranking/` - NoiseFilter, Frecency, SortKey, TopN
- [x] **Gate** - section 7 invariants pass

### Stage 2 - Contracts
- [x] DTOs, protocol version - define
- [x] `ISearchService` - define with PolyType shapes
- [x] **Gate** - builds AOT compatible

### Stage 3 - App: programs only
- [x] App `NativeMethods.txt`, `NativeMethods.json` - add
- [x] `Program.cs`, `App.xaml` - single instance
- [x] `Window/` - placement, backdrop, show/hide
- [x] `Hotkey/` - global hotkey
- [x] `Controls/DotsIndicator` - build
- [x] `Styles/Metrics.xaml`, transitions - build
- [x] `Apps/` - enumeration
- [x] `ViewModels/`, `Views/`, `Launch/` - in-place list diff, views, launch
- [ ] **Gate** - hotkey → type → Enter opens a program; section 8 alignment and animation pass visual check

### Stage 4 - Indexer: scan
- [x] Indexer `NativeMethods.txt`, `NativeMethods.json`, manifest - add
- [x] `Ntfs/` - VolumeHandle, MftEnumerator
- [x] `Index/` - NameBuffer, RecordStore, PathResolver
- [x] **Gate** - console output matches known files; scan target met

### Stage 5 - IPC
- [x] Indexer `Ipc/` - pipe ACL, server
- [x] App indexer launcher (`runas`), RPC client - build
- [x] `Search/` - result merger
- [ ] **Gate** - UAC accept and decline work

### Stage 6 - Live index
- [x] `Ntfs/JournalReader` - build
- [x] `Index/Snapshot` - build
- [x] Journal reset - rescan
- [x] **Gate** - create, rename, delete appear; restart restores index

### Stage 7 - Harden
- [x] Benchmarks - add
- [ ] App gate (3a) - run on x64
- [x] MSIX package (`packaging/pack-msix.ps1`) - installs unsigned; installed app passes the UI check
- [ ] **Gate** - section 13

### Stage 8 - Icons, launch, layout fixes
Requested by the owner, 2026-12-29. Causes marked "suspected" - confirm before fixing.

**Layout** (measure with a full list: 8 rows, client height 8 + 56 + 8 x 48 + 8 = 456 DIP)
- [x] Last row cut off (seen: 8th row, Spotify) - suspected: window size includes a frame; size the client area (`ResizeClient`)
- [x] Magnifier and query text sit low - center both in the query row; recheck after the client-size fix
- [x] White line around the window - remove DWM border
- [ ] Faint diagonal dotted line over highlighted rows - reproduce, find cause (highlight brush, opacity transition, capture or GPU), remove
- [x] `ui-check.ps1`, CI smoke test - measure client height, not window rect

**Query row**
- [x] Clear (X) button - remove from the `TextBox` template, with its function; Esc unchanged

**Result rows**
- [x] Text type label - remove with `TypeLabel`, `LabelKey` and its strings
- [x] Type glyph - move to the right column; launch dots share the column
- [x] Shell icons - left column; type glyph stays until loaded and on failure

**Ranking**
- [x] `.lnk .url .appref-ms` - category 1; shortcuts already represented by an app stay removed
- [x] `Windows\Recent` - noise path, and its shortcuts rank as files, not programs

**App**
- [x] App icon - `ApplicationIcon` and window icon
- [x] Tray icon - same magnifier; left click opens; menu: Open, Quit; restore after Explorer restart
- [x] Launch through Explorer - programs stay open after the App quits

- [ ] **Gate** - full list shows 8 whole rows at 100%, 150%, 200%; launched program survives quit; screenshots pass

## 12a. Git commits
**Goal:** history of a maintained repository; commit as work progresses, never one bulk commit.

**Content**
- Each commit - serious, real implementation or reimplementation
- Patches, fixes, hacks, workarounds - never committed
- Defect before commit - solve before commit
- Defect in committed code - reimplement affected part, as `refactor`
- Docs, config changes - inside the related implementation commit
- `main` - always push to `main`

**Format** (Conventional Commits)
```
type(scope): imperative summary, max 72 chars

Why the change exists. Notable decisions or limits.
```
- Types - `feat`, `perf`, `refactor`, `test`, `build`, `ci`
- Scopes - `app`, `indexer`, `core`, `contracts`, `ui`, `search`, `ipc`, `repo`

**Rules**
- Each commit - zero warnings, existing tests pass
- Tests - same commit as covered code
- Scope - no unrelated changes; no mixed formatting and logic
- Never commit - generated files, binaries, secrets; add `.gitignore` first
- Staging - named files; review `git diff --staged`
- Author - configured git author; git config unchanged
- Branch - commit on `main`, always push without asking; no new branches
- Force push, history rewrite, tag - ask first (release tags created by CI excepted)

**Planned sequence** (split further if needed)
| Done | Stage | Commits |
|---|---|---|
| [x] | 0 | `build(repo): scaffold solution and package pins` · `build: keep en-US resources only` · `ci: add build and test workflow` · `build: verify AOT spike` |
| [x] | 1 | `feat(core): add search models` · `feat(core): add matcher` · `feat(core): add ranking and top-N` |
| [x] | 2 | `feat(contracts): add search service contract` |
| [x] | 3 | `feat(app): add single instance and search window` · `feat(app): add global hotkey` · `feat(ui): add dots indicator` · `feat(ui): add metrics and transitions` · `feat(search): enumerate installed apps` · `feat(search): show and launch results` |
| [x] | 4 | `feat(indexer): enumerate MFT` · `feat(indexer): add record store and path resolver` |
| [x] | 5 | `feat(ipc): add secured pipe server` · `feat(app): launch elevated indexer` · `feat(search): merge file results` |
| [x] | 6 | `feat(indexer): tail USN journal` · `feat(indexer): persist snapshot` · `feat(indexer): rescan on journal reset` |
| [x] | 7 | `test: add benchmarks` · `build: add installer` |
| [ ] | 8 | `refactor(ui): size and frame the window by client area` · `refactor(ui): remove clear button and type label` · `feat(ui): show shell icons` · `feat(search): rank shortcuts as programs` · `refactor(app): launch through Explorer` · `feat(app): add app and tray icons` |

## 13. Done
**Goal:** every box ticked.

- [ ] Commits - real implementations (12a), clean build
- [ ] Values - single source only (10a)
- [x] CI - passes on x64
- [x] Published output - en-US resources only
- [x] Build and publish - zero warnings
- [x] Tests - pass
- [ ] Published binaries - pass 3a gate
- [x] Ranking invariants - covered
- [ ] UAC - accept and decline verified
- [x] Forbidden visuals, packages - none
- [x] Decisions - recorded

## 14. Agent behavior
- New dependency, scope change, security model change - ask first
- API signatures - verify against current docs; no guessing
- Unverified items, missed targets - report plainly
