# CLAUDE.md: Spotlight

Windows 11 local search launcher. C#, WinUI 3, x64. Stage: polish.
Flow: hotkey → type → Enter. Apps rank above files.

## Rules

### Scope
- In: installed apps; files/folders on local NTFS; open; one top-center window; tray; right-click menu (start at sign-in, apps only); MSI
- Out: web, network drives, cloud, telemetry, content search, calculator, conversions, dictionary, clipboard history, plugins, settings UI, custom themes, previews, auto-update, service, driver
- Out (verification): 150%/200% scale, high contrast
- Scheduled tasks: indexer task only

### Agent
- push to main always
- API signatures: verify against current docs
- Report unverified items and missed targets

### Dependencies
- Order: platform API (BCL, Windows App SDK, WinRT, Win32/CsWin32) → maintained NuGet → custom code
- Custom code: record rejected options in `docs/decisions.md`
- Package: stable, permissive, widely adopted; central exact pins; no preview
- Elevated process: Microsoft packages only; exception: `StreamJsonRpc` + transitives

### Stack
| Item | Version |
|---|---|
| .NET SDK / C# | 11.0.1xx / 15 |
| Microsoft.WindowsAppSDK | 2.7.2 |
| Microsoft.Windows.CsWin32 | 0.3.382 |
| CommunityToolkit.Mvvm | 8.4.2 |
| StreamJsonRpc | 2.26.154 |
| Microsoft.Extensions.Hosting | runtime match |
| xunit.v3, BenchmarkDotNet | latest stable |

- TFM `net11.0-windows10.0.26100.0`; min OS `10.0.22000.0`

### Native AOT
- `PublishAot=true`: Indexer, App (set in csproj). `IsAotCompatible=true`: Core, Contracts
- Zero trim/AOT warnings; `UnconditionalSuppressMessage` needs recorded reason
- Forbidden: `Reflection.Emit`, `Assembly.Load*`, `Type.GetType(string)`, `MakeGeneric*`, `dynamic`, `Expression.Compile`, `XamlReader.Load`, `[ComImport]`, built-in COM
- P/Invoke, COM: CsWin32 only; `CsWin32RunAsBuildTask`, `DisableRuntimeMarshalling`, `AllowUnsafeBlocks`, `comInterop.useComSourceGenerators`
- DI: explicit registration; no scanning; no open generics over value types
- Binding: `x:Bind`; unavoidable `{Binding}`: `partial` + `[GeneratedBindableCustomProperty]`
- `[ObservableProperty]`: partial properties
- App gate: hotkey, enumeration, search, launch, elevation, IPC, 1000 show/search/hide cycles. Fail: App only → `PublishAot=false`, `PublishReadyToRun=true`, record reason

### Code
- I/O async + `CancellationToken`; UI thread never blocked
- Handles: `SafeHandle`
- MVVM; code-behind: view behavior only
- New feature = class or data entry + one registration
- No magic numbers/strings (exempt: `0`, `1`, CsWin32 constants)
- Invalid config: default, log once. Elevated config: install folder only
- Config binding: source generator

### Single source (§10a)
| Concern | Source |
|---|---|
| Hotkeys, limits, delays, scan, noise, extensions | options classes, `appsettings.json` |
| Category order/glyph/label | `CategoryCatalog` |
| Sources / criteria / actions | `ISearchSource` / `IRankingCriterion` / `IResultAction` |
| Keys | key map |
| Sizes, spacing, durations | `Styles/Metrics.xaml` |
| Glyphs / text | `Styles/Glyphs.xaml` / `Strings/en-US/Resources.resw` |
| Paths / volumes | known-folder APIs / runtime enumeration |
| Pipe name, protocol | `Contracts` |
| Versions | `Directory.Packages.props`, `global.json` |

### Locale
- en-US resources only; no other `.resw`/`.resx`; publish strips other `.mui`
- App starts on non-English Windows; any-language names searchable

### Processes
- App: medium integrity, single instance (`AppInstance`), never elevated
- Indexer: `requireAdministrator`; on demand (first file search, apps only off); exit: 5 min idle or App exit
- Indexer: no launch, write, delete or execute on user files; admins only
- Task: per user, highest privileges, interactive token, no trigger, no caller arguments; Program Files target only; re-register on path change
- No task (other paths, `WindowsApps`): UAC per start
- UAC declined (1223): apps work; row "File search needs admin. Enter to retry."
- Launch: `IShellDispatch2.ShellExecute` (parent `explorer.exe`); no shell: `ShellExecuteEx`
- Apps only (default off): no indexer; AppsFolder, taskbar pins, Start menu, desktops, Quick Launch; `.exe .lnk .appref-ms`, launcher-scheme `.url`

### IPC and security
- Named pipe, `FirstPipeInstance` (name taken → exit), ACL = App user SID; name derived from SID
- Server checks client PID + image path; App checks server image path before first request
- Methods: `Search(query, limit, ct)`, `GetStatus()`, `Shutdown()`; keystroke cancels previous
- `NerdbankMessagePackFormatter` + `LengthHeaderMessageHandler`; never `JsonMessageFormatter`/`MessagePackFormatter`
- `[JsonRpcContract]`, PolyType shapes, source-generated server target, `EnableStreamJsonRpcInterceptors`
- Indexer binaries: admin-writable dir. Snapshot: `%ProgramData%\Spotlight`, admins only
- No queries or paths logged at default level
- Known risk: same-user process passing the filter reads file names, starts task without prompt

### Indexing
- USN journal: query/create → store ID + next USN → `FSCTL_ENUM_USN_DATA` → tail `FSCTL_READ_USN_JOURNAL`
- Paths resolved lazily from parent chain
- Snapshot atomic; start: load + replay; journal ID changed or purged → rescan
- Forbidden: `Directory.EnumerateFiles` crawl; copying Everything code
- Names in one UTF-16 buffer; struct records; readers never block
- Names only; non-NTFS skipped and reported; one hard-link name accepted

### Ranking (§7)
- AppsFolder refresh on show if older than 60 s
- `OrdinalIgnoreCase`, `Span` search; path match only if query has `\`
- Sort: category (app < loose program/launcher shortcut < folder < file) → noise → match (exact, prefix, word start/acronym, substring, subsequence [apps only]) → frecency → name length → depth → path
- Noise: `WinSxS`, `Temp`, `$Recycle.Bin`, `node_modules`, uninstallers; `Windows\Recent` shortcuts rank as files
- Invariants (tested): app above every file; deterministic; app-represented shortcut/exe removed; apps render first, files append, selection fixed; bounded top-N heap

### UI
- Borderless, topmost, not in taskbar/Alt+Tab; cursor monitor, centered, top 18% of work area; per-monitor DPI
- 680 DIP wide; max 8 rows; full = 8+56+8×48+8 = 456; client area = window
- `DesktopAcrylicBackdrop`, system theme
- Keys: Alt+Space toggle; Up/Down; Enter; Esc/focus loss hide + clear; Ctrl+Q quit both
- Row: type glyph, shell icon (`SIIGBF_ICONONLY`, async, cached, empty until loaded), title/subtitle; right column: dots
- No clear button, type label, thumbnails, emoji, third-party fonts
- Segoe UI Variable, Segoe Fluent Icons; app icon: Fluent UI System Icons (MIT), 16–256 px; tray/window black or white by theme
- Tray: only quit.
- Grid 4 DIP; padding 8; query row 56; result row 48; row padding 12; columns 32; glyph/icon 20; gap 12
- Long name: end trim; long path: middle trim; `UseLayoutRounding`; selection/scrollbar never shift content
- Progress: indexing only, "Indexing" + text dots, 400 ms (`""` `.` `..` `...`, then third blinks); no rings, bars, spinners, shimmer

### Animation
| Case | ms |
|---|---|
| Show / hide: fade | 120 / 80 |
| First results, late files, empty/error row: fade in | 120 |
| Row move / new / removed | 100 / 100 / 80 |
| Selection cross-fade | 80 |

- Platform transitions first; decelerate in, accelerate out; no bounce, overshoot, scale, stagger, slide
- Diff by stable ID, never clear/refill; unchanged rows static
- New keystroke retargets from current values; input never delayed
- One resize per result set: grow before fade in, shrink after fade out
- System animations off: instant, static `...`; timers stop when hidden

### Performance
| Metric | Target |
|---|---|
| Hotkey → visible | < 100 ms |
| Keystroke → results, 1M, p95 | < 30 ms |
| Initial scan, 1M, SSD | < 15 s |
| Indexer memory, 1M | < 250 MB |
| Idle CPU | ~0% |

### Build and CI
```
dotnet build Spotlight.slnx -p:Platform=x64
dotnet test --project tests/Spotlight.Core.Tests
dotnet test --project tests/Spotlight.Indexer.Tests   # integration: elevated
dotnet publish src/Spotlight.Indexer -c Release -r win-x64
dotnet publish src/Spotlight.App -c Release -r win-x64
dotnet run -c Release --project tests/Spotlight.Benchmarks
```
- Jobs: `test`, `build` → `ui`, `msi` → `ui-msi`; `package` → `ui-msix`; `release`
- Release: push to `main`, all pass → `v1.0.<run>` with MSI + MSIX (unsigned); only job with `contents: write`
- `*.md`, `docs/`: no run. Stability run: manual. Actions pinned to SHA
- MSI: VS Installer Projects 3.0.0, Program Files, uninstall removes task
- MSIX: self-contained, `Add-AppxPackage -AllowUnsigned`

### Git
- `type(scope): imperative` ≤ 72; body: why
- Types: `feat perf refactor test build ci`; scopes: `app indexer core contracts ui search ipc repo`
- Commit to `main`, push; no new branches; git config unchanged
- Each commit: real implementation, zero warnings, tests pass, tests included
- No `fix`/hack commits; committed defect → `refactor` of affected part
- Staged by name; no binaries, generated files, secrets

## Fixed bugs
| Bug | Commit |
|---|---|
| Query focus lost before layout; keys ignored | `42029ad` |
| Stale keystroke overwrote newer results; Enter on stale rows | `ea57b53` |
| Restored snapshot held excess memory | `64c8c36` |
| 8th row clipped; query row low | `12feb23` |
| White window border | `d7bae3f` |
| `Recent` shortcuts above their documents | `b6df907` |
| Launched programs not parented to Explorer | `e9427d8` |
| MSIX shipped managed, not native, binaries | `3a9b35f` |
| MSIX startup task named missing file; pack failed | `9cbbe14` |
| Themed icons missing; App build failed | `7979e6c` |
| MSIX: scheduled task refused (`0x80070005`); no file search | `94696da` |
| Apps-only build errors | `8ba90fd`, `5133989` |
| MSI uninstall action broke setup build | `dae6971` |

## Structure
```
Spotlight.slnx  global.json  Directory.{Build.props,Build.targets,Packages.props}
.github/            workflows/ci.yml; scripts/{ui,stress}-check.ps1
docs/decisions.md
packaging/          pack-msi.ps1, pack-msix.ps1
src/
  Spotlight.App/        WinUI 3, standard user
    Apps/ Search/ Launch/ Hotkey/ Tray/ Settings/ Options/
    Window/ Views/ ViewModels/ Controls/ Icons/ Styles/ Strings/en-US/ Assets/
  Spotlight.Indexer/    elevated, no UI
    Ntfs/ Index/ Ipc/
  Spotlight.Core/       pure C#; no Windows UI, no P/Invoke
    Abstractions/ Input/ Matching/ Models/ Options/ Ranking/
  Spotlight.Contracts/  RPC interface, DTOs, protocol
tests/
  Spotlight.Core.Tests/  Spotlight.Indexer.Tests/  Spotlight.Benchmarks/
```
- App → Core, Contracts; Indexer → Core, Contracts; Contracts → Core; Core → none
- Win32 names: `NativeMethods.txt` of the calling project

## Todo cross out these after done
- Remove msix and its related functionality and mentions publish msi only  - do first
- Add the missing black/white .ico files	Do first - check if done 
- Recolour package PNGs from blue	Black/white by theme where Windows allows it - Fix shell icon fringing and aliasing	Cause still to be confirmed - check if done - do third
- WinUI 3 tray menu, Quit only Keeps Shell_NotifyIcon, no new package - check if done 
- Fix the tray "Open" step in ui-check.ps1	- check if done 
- Move query text next to the magnifier icon - do second
- Sync CLAUDE.md with the dots and context menu - check if done 
- Animations look too abrupt. - check if done 
- Remove hotkey keybind field from context menu and its functionality and change context menu to flow down below instead of up and make it slimmer.
- make it strip out pdb and other not needed files publish debug off release stripped builds only

## Open
- The 30 ms keystroke target is missed (it's still listed as a target).
- Alignment at 100% scale is unchecked.
- The elevation part of the Native AOT gate is unverified.
- The MSIX hasn't been installed on Windows 11.
- The idle exit, theme icons, right-click menu and indexing dots have no UI test.
- The single-source-of-values rule hasn't been audited.
