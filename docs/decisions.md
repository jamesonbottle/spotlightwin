# Decisions

## Stage 0

- **Versions (read from nuget.org and dotnet.microsoft.com, 2026-12-29):** .NET SDK 11.0.101,
  Windows App SDK 2.7.2, CsWin32 0.3.382, StreamJsonRpc 2.26.154, xunit.v3 4.0.4,
  BenchmarkDotNet 0.15.8 (latest stable).
- **Package age:** the 12-month update requirement was dropped by the owner on 2026-12-29.
- **Stage 0 gate (CI, windows-2025, x64, commit 12e930a):** WinUI builds and AOT-publishes on
  .NET 11 with warnings as errors, so no .NET 10 fallback.

## Stage 1

- **Matching (custom code):** BCL span search does the scanning. BCL has no word-start or initials
  classification; fuzzy-match packages (such as FuzzySharp) return similarity scores, not the
  ordered match kinds of section 7.
- **Top-N:** BCL `PriorityQueue`. **Frecency:** custom, a few lines of half-life decay.
- **Shortcuts:** file names carry no link target, so a `.lnk` counts as represented when it is named
  after an app in the current results.
- **Not yet covered:** "app results render first, selection never moves" needs the result merger
  (stage 5) and the list view (stage 3); Core only guarantees that apps sort first.

## Stage 4

- **Concurrency:** append-only records plus BCL `ConcurrentDictionary` for ids. Publishing immutable
  copies was rejected: each change would copy the whole table.
- **Gate (CI, windows-2025, x64):** 1,392,941 entries scanned in 3.7 s; a known file resolved to its path.

## Stage 5

- **Candidates:** the indexer ranks without launch history, so the app asks for 64 and re-ranks. A
  rarely matched but often opened file past the 64th is not shown.
- **Indexer window:** built as a Windows program, so elevation opens no console.

## Stage 6

- **Journal:** polled every 500 ms; a blocking read on a synchronous handle cannot be cancelled cleanly.
- **Snapshot:** hand-written, versioned; folder and file must be owned by Administrators or SYSTEM.
- **Gate (CI, elevated):** create, rename, delete and changes made while stopped appear; a journal
  mismatch rescans.

## Stage 7 (CI, windows-2025, x64, 1.39M entries, 2026-12-29)

- **Met:** scan 3.4 s; hotkey to visible 57 ms median, 79 ms p95; 1,000 show/search/hide cycles;
  indexer 226 MB after loading, 288 MB after the run; idle CPU 0.00%.
- **Missed, keystroke under 30 ms:** rare words 4-42 ms, short common ones 77-91 ms, path queries
  272 ms (medians, indexer search only). Likely next steps: a sorted or n-gram index for names, and
  folder paths cached between queries.
- **Unexplained:** one earlier stress run read 99.5% idle CPU; two later runs read 0.00%.
- **Open:** UAC accept and decline with a real prompt (CI has UAC off); 150% and 200% scale, high
  contrast and animation; installer. Until installed under
  `%ProgramFiles%`, the elevated indexer sits in a folder a standard user may be able to change.

## Keystroke search (2026-12-29)

- **Pruning:** a full result list rejects names on category and length before reading them.
- **Path queries (custom code):** a streaming prefix-function match carries each folder's state to
  its children, so paths are built only for candidates. The BCL has no resumable substring search;
  cached path strings were rejected for the memory they hold.
- **Parent hint:** kept in the record's former padding, so a record stays 32 bytes.
- **Limit:** folder parts of a path query fold case per UTF-16 unit, so a cased character outside the
  Basic Multilingual Plane matches there only in the same case.

## Ranking without paths (2026-12-30)

- **Per folder:** noise flag, shortcut demotion and depth are worked out once per folder and query, so
  most candidates are rejected before a path exists. A flag stored in the record was rejected: a
  folder rename would have to rewrite everything below it.
- **Paths:** written into a reused buffer; a string is made only for an entry that enters the results.
- **Folder pass:** a path query that no folder holds reads only names starting with its last part.

- **Measured (CI, windows-2025, 1.39M entries, commit c84c6bd, p95):** `e` 64 ms, `co` 60, `con` 45,
  `setup` 23, `readme` 55, `vsc` 37, `zzqqxx` 2, `windows\sys` 66, `c:\windows\li` 71. The 30 ms target
  is still missed for most queries. Indexer private memory after loading: 209 MB.

## Row layout (2026-12-30)

- **Order (owner):** type glyph, shell icon, text; the right column holds only the dots.
- **No stand-in glyph:** the icon column stays empty until the shell icon loads, or when there is none,
  because the type glyph beside it already says what the entry is.

## Platforms (2026-12-29)

- arm64 dropped by the owner; x64 only.

## Window frame (2026-12-29)

- **No frame:** the borderless presenter keeps `WS_DLGFRAME`, which drew a white line and made the
  outer window larger than its content. Clearing the style was rejected: the line stayed. The window
  answers `WM_NCCALCSIZE`, so window size and content size are the same.

## Query box (2026-12-29)

- **No clear button:** a short `TextBox` template with only the text and placeholder parts.
  `AcceptsReturn` (hides the button as a side effect) and removing the button from the visual tree
  after load were rejected.

## Recent shortcuts (2026-12-29)

- **Ranked as files:** a noise flag only orders within a category, so a `Windows\Recent` shortcut
  in the program category still sat above the document it points to (seen in the CI UI check).

## Icons, tray and launch (2026-12-29)

- **Tray icon:** `Shell_NotifyIcon` as listed in the Win32 map; no tray package was added.
- **Icon:** Fluent UI System Icons `search` (MIT). The program file keeps the blue (#0078D4) one; tray
  and window take a black or white copy to suit the taskbar theme (owner, 2026-12-30).
- **Launch:** Explorer reports no launch errors, so a missing file or folder is checked first.
- **Gate (CI, windows-2025, 100% scale):** eight whole rows, no window frame, Explorer is the parent
  and the program survives quit, tray click and menu work.
- **Open:** 150% and 200% scale; the dotted line over highlighted rows (not seen in CI screenshots);
  rounded corners and border on Windows 11.

## Tray restore (2026-12-29)

- **Check (CI, windows-2025, commit 80dac12):** the tray icon returns after an Explorer restart, in the
  published and in the installed app.

## MSIX (2026-12-29)

- **Unsigned MSIX:** chosen by the owner. Needs Windows 11, the unsigned-publisher OID and an
  administrator PowerShell. Windows installs it under `WindowsApps`, which a standard user cannot
  change, so the elevated indexer is protected.
- **`allowElevation`:** restricted capability, needed to start the indexer through UAC.
- **Build:** single-project MSIX with `UseOptimizedPublish=false`
  (microsoft/WindowsAppSDK#6897). The tooling packs before native compilation, so the script
  takes binaries from the publish output, adds the indexer and repacks with `makeappx`. A hand-written layout was rejected: the MSIX tooling generates the
  resource index and the Windows App SDK registrations.
- **Check (CI, windows-2025, commit 3a9b35f):** the package installs unsigned and the installed app
  passes the UI check. Installing on Windows 11 itself is not yet verified.

## Indexer task (2026-12-30)

- **`schtasks.exe`:** the indexer registers, and the app queries and runs, the task with the Windows
  tool and a task definition built with BCL XML. The Task Scheduler COM interfaces through CsWin32 were
  rejected: more native surface for the same three operations.
- **Definition file:** written to the administrators-only folder in `%ProgramData%`, never to a folder
  where a user process could swap it before an elevated read.
- **App lifetime:** the indexer exits when the app closes the pipe, so it needs no process ID.
- **MSIX gets no task (CI, commit b899532):** the scheduler's start of the indexer under
  `WindowsApps` fails with `0x80070005`, so a packaged copy asks through UAC on every start. No
  released form has a task until the owner picks another target.
- **Open:** CI runs with UAC off, and runs no unpackaged copy under Program Files, so the task path
  is unverified.

## Apps only (2026-12-30)

- **Shortcut folders:** read by the app with BCL enumeration; Quick Launch, which has no BCL name,
  through `SHGetKnownFolderPath`. Its subfolders hold the taskbar pins.
- **Duplicates:** one entry per file name without extension, the Start menu first.
- **Setting:** a marker file beside the hotkey in local app data.

## MSI (2026-12-30)

- **Visual Studio setup project:** the owner asked for the native Microsoft installer. It installs
  under Program Files, where the indexer's scheduled task can start it.
- **Generated project (custom code):** a `.vdproj` names each file and takes no wildcard, so
  `packaging/pack-msi.ps1` writes it from the publish output; the file is never committed.
- **Task removal:** an uninstall action runs `Spotlight.Indexer.exe --unregister`.
