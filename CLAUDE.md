# CLAUDE.md: Spotlight

Windows 11 local search launcher. C#, WinUI 3, x64. Stage: polish.
Flow: hotkey → type → Enter. Apps rank above files.

## Rules

### Scope
- In: installed apps; files/folders on local NTFS; open; run as administrator; `>` commands; one top-center window; tray; right-click menus (query row: start at sign-in, open with Windows key, apps only, Windows tools in list, user apps only, app list order; result: run as administrator, open file location, save / remove from saved; native menu; opens downward, clear of the pointer); MSI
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
| User settings | `AppSettings`, saved by `SettingsStore` as `settings.json` in local app data |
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
- Indexer: no launch, write, delete or execute on user files (except removing the app's own data at uninstall); admins only
- Launch history and saved items: DPAPI, current user
- Task: per user, highest privileges, interactive token, no trigger, no caller arguments; Program Files target only; re-register on path change
- No task (other paths): UAC per start
- UAC declined (1223): apps work; row "File search needs admin. Enter to retry."
- Launch: `IShellDispatch2.ShellExecute` (parent `explorer.exe`); no shell: `ShellExecuteEx`
- Settings narrow downward: apps only off (apps and files) → apps only (apps) → user apps only (the user's apps); user apps only is greyed out and without effect while apps only is off (its value is kept); Windows tools in list is greyed out while user apps only is in effect
- User apps only (default off): apps come from taskbar pins, desktops and Start menu (user and all users) plus the packaged (Store and built-in) apps of AppsFolder, leaving out the Start menu (user and all users) folders Accessibility, Maintenance, Windows Accessories, Windows PowerShell, Windows System and Windows Tools; no shell links; a subset of apps only; files unaffected
- App list (unless user apps only), the same with apps only on or off: AppsFolder, taskbar pins, Start menu, desktops, Quick Launch, listed and searched as one app list with the shell links, holding every user app; a `.exe` is listed under its file description; entries without a title are left out; `.exe .lnk .appref-ms`, launcher-scheme `.url`
- Apps only (default on): no indexer; off: files are searched too, the app list is unchanged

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
- Empty query: apps only (AppsFolder, or user apps), A–Z without letter headers; names starting with no letter on top; accented letter = base letter
- `>` prefix: enters command mode (the `>` leaves the box; Backspace at the start returns to search); the rest is run as typed (quotes around a program with spaces, variables expanded, start in the user folder); no result rows (Enter runs, Shift+Enter as administrator); not recorded in history; the program name is suggested behind the text in the placeholder color, Tab completes it, Enter and Shift+Enter run the suggested name (programs on `PATH` and in `App Paths`; preferred names first, then shortest)
- Indexer: non-empty query only
- `OrdinalIgnoreCase`, `Span` search; path match only if query has `\`
- Query: outer and repeated spaces dropped (`d ` = `d`, no new search); spaces in a name query mean all words, any order; in order, a space stands for any run of `` ._-+,()[]``; path queries are literal
- Sort: category (app < loose program/launcher shortcut < folder < file) → noise → match (exact, prefix, word start/acronym, all words at word starts, substring, all words anywhere, subsequence [apps only, one word]) → frecency → name length → depth → path
- Library folders (Desktop, Documents, Downloads, Music, Pictures, Videos; known-folder APIs; file search only): a source before the file search, so above every other file and folder, shortcuts included
- Shell links (`ShellLinkOptions`: Windows tools and `shell:` folders): matched with the apps except under user apps only; in the empty-query list except under user apps only; left out when an app has the same name or target, or the file is missing
- Windows tools in list (menu; Default / Show all / Show most used; greyed out under user apps only): what the empty-query list holds under apps only and file search alike; Default: the links; All: every link and task; Most used: those opened before; search finds all of them under every choice; overrides "never in the empty-query list" below
- Windows tasks (the shell's All Tasks folder): matched by a query with the apps except under user apps only; never in the empty-query list; left out when an app or link has the name; no run as administrator; started from the app (`ShellExecuteEx`), not through Explorer
- Noise: `WinSxS`, `Temp`, `$Recycle.Bin`, `node_modules`, uninstallers; `Windows\Recent` shortcuts rank as files
- Invariants (tested): app above every file; deterministic; app-represented shortcut/exe removed; apps render first, files append, selection fixed; bounded top-N heap

### UI
- Borderless, topmost, not in taskbar/Alt+Tab; cursor monitor, centered, top 18% of work area; per-monitor DPI
- 680 DIP wide; one height: 8+48+8+8×48+8 = 456, whatever is listed (empty space below few matches); max 8 rows, the app list scrolls; no matches and errors with no rows: message centered below the query row; client area = window
- `MicaBackdrop` (blurred wallpaper, as in Settings), system theme
- Scrolling: stock `ListView` scroller with its own template; the position is a 2 DIP indicator in an 8 DIP gutter right of the rows, centered between the row highlight and the window edge, from the first item's highlight (below a leading heading) to the last visible one's, always shown while there is more to scroll, takes no input, one form; Up/Down scroll with the platform's bring-into-view animation; one wheel notch moves one row, touch and touchpad come to rest on a row
- Open with Windows key (default off): a lone tap of either Win key toggles instead of opening Start; combinations, Win+click and Win+wheel stay the system's; low-level hooks on their own thread, mouse hook only while Win is held
- Keys: Alt+Space toggle (not registered while the Windows key opens the window); Up/Down; Enter; Shift+Enter run first result as administrator; Backspace at the start of a command leaves command mode; Tab completes a command; Esc/focus loss hide + clear; Ctrl+Q quit both
- Run as administrator: apps, `.exe .bat .cmd .lnk .msc`, commands
- Row: type glyph, shell icon (`SIIGBF_ICONONLY`, async, cached, empty until loaded), title/subtitle; right column: dots
- App list order (menu; A to Z / Most used on top, default A to Z): most used adds up to `MostUsedApps` (7) launched apps, by frecency, under "Most used" after "Pinned"; saved items are left out of it; "All" still holds them
- Icons: app, link and task icons are read ahead in the background and stored in `icons.dat` (hashed keys), checked against the shell once per run; file icons are not stored; Windows task item IDs are kept from the listing
- Pinned: saved items of any kind (saved or removed from a result's right-click menu) lead the empty-query list, A–Z, whatever the app modes, under "Pinned"; the app list follows under "All", still holding them; nothing saved: no headings; headings are rows of the result height in the placeholder's text style, never selected or clicked
- Query row: magnifier in the shell icon column, beside the text (in command mode a `>` chevron of the same size and center, placeholder "Run"); text aligned with titles
- No clear button, type label, thumbnails, emoji, third-party fonts
- Segoe UI Variable, Segoe Fluent Icons; app icon: Fluent UI System Icons (MIT), 16–256 px; tray/window black or white by theme; program file and shortcut white with black outline, 16–256 px
- Tray: right-click menu with Quit only (plain Win32 menu); left click does nothing
- Grid 4 DIP; padding 8; query row 48; gap under it 8; result row 48; row padding 12; columns 32; glyph/icon 20; gap 12
- Long name: end trim; long path: middle trim; `UseLayoutRounding`; selection/scrollbar never shift content
- Progress: indexing and first-time icon reading only, "Indexing" + text dots, 400 ms (`""` `.` `..` `...`, then third blinks); no rings, bars, spinners, shimmer

### Animation
| Case | ms |
|---|---|
| Show / hide (also after a launch): whole-window fade | 100 / 100 |
| Empty/error row: fade in | 130 |
| Selection cross-fade | 80 |
| Apps only off, a place in the list changes: old row out / new row in | 100 / 130 |

- Platform transitions first; decelerate in, accelerate out; no bounce, overshoot, scale, stagger, slide
- Result list, apps only on: no item animations (add, remove, reorder)
- Result list, apps only off: every change fades, empty-query list included: each place that comes to show something else cross-fades (apps, files, folders, headings), a message that goes away fades out; no movement; rows from the sources after the apps stay until the new ones arrive, and Enter on such a row waits for them unless the user moved to it
- Diff by stable ID, never clear/refill; unchanged rows static
- New keystroke retargets from current values; input never delayed
- No resize after the window is placed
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
- Publish: Release only, no `.pdb`, `.winmd` or unused package files
- Release programs (`src/Directory.Build.props`): compiled for speed; no debugger support, stack traces, framework exception messages, event sources or metrics. Baseline CPU only; globalization kept
- Jobs: `test`, `build` → `ui`, `msi` → `ui-msi`; `release`
- Release: push to `main`, all pass → `v1.0.<run>` with MSI (unsigned); only job with `contents: write`
- `*.md`, `docs/`: no run. Stability run: manual. Actions pinned to SHA
- MSI: VS Installer Projects 3.0.0, Program Files, uninstall removes task and stored data; upgrade keeps data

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
| Themed icons missing; App build failed | `7979e6c` |
| Apps-only build errors | `8ba90fd`, `5133989` |
| MSI uninstall action broke setup build | `dae6971` |
| Right click on a result opened the settings menu | `4db7fa0` |

## Structure
```
Spotlight.slnx  global.json  Directory.{Build.props,Build.targets,Packages.props}
.github/            workflows/ci.yml; scripts/{ui,stress}-check.ps1
docs/decisions.md
packaging/          pack-msi.ps1
src/
  Spotlight.App/        WinUI 3, standard user
    Apps/ Search/ Launch/ Hotkey/ Tray/ Settings/ Options/
    Window/ Views/ ViewModels/ Controls/ Icons/ Styles/ Strings/en-US/ Assets/
  Spotlight.Indexer/    elevated, no UI
    Ntfs/ Index/ Ipc/
  Spotlight.Core/       pure C#; no Windows UI, no P/Invoke
    Abstractions/ Imaging/ Matching/ Models/ Options/ Ranking/ Settings/
  Spotlight.Contracts/  RPC interface, DTOs, protocol
tests/
  Spotlight.Core.Tests/  Spotlight.Indexer.Tests/  Spotlight.Benchmarks/
```
- App → Core, Contracts; Indexer → Core, Contracts; Contracts → Core; Core → none
- Win32 names: `NativeMethods.txt` of the calling project

## Todo cross out these after done
- ~~Remove the second package format; publish MSI only~~
- ~~Add the missing black/white .ico files	Do first~~
- ~~Icons legible on either theme at every size: tray and window switch black/white; program file, Start menu and installed-apps list use white with a black outline (Windows cannot switch a file icon by theme)~~
- ~~Fix shell icon fringing and aliasing: straight alpha and shell downscaling (checked in CI screenshots at 100%)~~
- ~~Tray: plain menu, Quit only, left click does nothing; `Shell_NotifyIcon`, no new package~~
- ~~Fix the tray "Open" step in ui-check.ps1~~
- ~~Put the magnifier next to the query text~~
- ~~Sync CLAUDE.md with the dots and context menu~~
- ~~Animations look too abrupt.~~
- ~~Remove hotkey keybind field from context menu and its functionality and change context menu to flow down below instead of up and make it slimmer.~~
- ~~make it strip out pdb and other not needed files publish debug off release stripped builds only~~
- ~~Command mode: `>` query prefix runs the remainder as a command (`>cmd`)~~
- ~~Shift+Enter: run first result as administrator~~
- ~~Result row right-click menu: "Run as administrator", `GlyphAdmin` icon, same action; style as the query box settings menu~~
- ~~Result list: remove item animations (add, remove, reorder)~~
- ~~Empty query: apps only, A–Z, letter headers for populated letters only; `#` group (all other names) on top~~
- ~~Indexer results: non-empty query only~~
- ~~`>` query: chevron glyph replaces the magnifier, no result row~~
- ~~`>` enters command mode instead of showing in the box~~
- ~~Open with Windows key turns Alt+Space off~~
- ~~No letter headers; app list and results the same fixed size; stock scroll bar~~
- ~~Fade 100 ms~~
- ~~Library folders rank higher~~
- ~~Result menu: "Open file location" for files~~
- ~~Common shell links: advanced system properties, group policy editor and the like~~
- ~~Scroll indicator outside the list, not interactive, never changing form~~
- ~~Main list scrolls exactly one item~~

## Open
- The 30 ms keystroke target is missed (it's still listed as a target).
- Alignment at 100% scale is unchecked.
- Touch and touchpad scrolling have no UI check.
- The elevation part of the Native AOT gate is unverified.
- The idle exit, theme icons, right-click menu items and indexing dots have no UI test.
- Run as administrator with a real UAC prompt, and for Store apps, is unverified.
- The Windows key does not reach the app while an elevated window is in front (UIPI): Start opens there, and Alt+Space is off too.
- Win+click, Win+wheel and a physical Win key are unverified; CI sends injected keys.
- The single-source-of-values rule hasn't been audited.
