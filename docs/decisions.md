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

## Indexer task (2026-12-30)

- **`schtasks.exe`:** the indexer registers, and the app queries and runs, the task with the Windows
  tool and a task definition built with BCL XML. The Task Scheduler COM interfaces through CsWin32 were
  rejected: more native surface for the same three operations.
- **Definition file:** written to the administrators-only folder in `%ProgramData%`, never to a folder
  where a user process could swap it before an elevated read.
- **App lifetime:** the indexer exits when the app closes the pipe, so it needs no process ID.
- **Open:** CI runs with UAC off, and runs no unpackaged copy under Program Files, so the task path
  is unverified.

## Pinned list (2026-12-31)

- **Headings:** rows of the result height in the one list; `ListView` grouping and a taller first row were
  rejected because they break the one-row scroll step.
- **Store (custom code, owner asked):** source-generated `System.Text.Json`, encrypted with DPAPI like
  the launch history, since it holds file paths. `settings.json` was rejected: it is plain text.

## Apps only (2026-12-30)

- **Shortcut folders:** read by the app with BCL enumeration; Quick Launch, which has no BCL name,
  through `SHGetKnownFolderPath`. Its subfolders hold the taskbar pins.
- **Duplicates:** one entry per file name without extension, the Start menu first.
- **One list (owner, 2026-12-31):** shortcuts join the installed apps before anything is typed too, so
  apps only holds every user app.
- **Setting:** replaced by the settings store below.
- **Default on (owner):** file search, and with it the indexer, is opt-in.

## Settings store (2026-12-30)

- **`settings.json` (custom code, owner asked):** `System.Text.Json` with a source generator, in local
  app data, replaced whole on each save. The uninstaller removes it with the other files, also for
  users who are signed out.
- **Rejected:** the registry, because the uninstaller reaches only the hives of signed-in users;
  `ApplicationData.GetForUnpackaged`, which keeps its settings in the registry too.
- **Markers:** `apps-only` and `file-search` are no longer read, only removed.

## MSI (2026-12-30)

- **Visual Studio setup project:** the owner asked for the native Microsoft installer. It installs
  under Program Files, where the indexer's scheduled task can start it.
- **Generated project (custom code):** a `.vdproj` names each file and takes no wildcard, so
  `packaging/pack-msi.ps1` writes it from the publish output; the file is never committed.
- **Task removal:** an uninstall action runs `Spotlight.Indexer.exe --unregister`.

## MSI only (2026-12-30)

- **One installer (owner):** the second package format and its code, jobs and images were removed.

## Program icon (2026-12-30)

- **White with a black outline (owner asked for theme-aware icons):** Windows shows a program or
  shortcut icon from the file and does not switch it by theme, so one image must read on both. The
  tray and window icons still switch. The blue icon is gone.

## Icon pixels (2026-12-30)

- **Shell icons (custom code):** read at 48 px and area-averaged to the drawn size; colors are
  premultiplied when the shell returns them straight. WIC's scaler was rejected: more native surface
  and it does not detect straight alpha. Scaling in XAML was rejected: it jags large reductions.

## Query row (2026-12-30)

- **Owner:** the magnifier sits beside the query text, in the shell icon column; rows are unchanged.
- **Centering (owner):** the query is in the middle of the space above the results. The row is 48 with
  8 under it; a 56 row plus padding above only put it 4 low. The window with results keeps its height.
- **Tray (owner):** the Win32 menu stays; a WinUI menu would need a second window.

## Spaces in a query (2026-12-30)

- **All words, any order:** what Everything (https://voidtools.com/support/everything/search_syntax)
  and fzf (https://junegunn.github.io/fzf/search-syntax) do with a space. Words found in the typed
  order, split only by filename separators, rank first.
- **Rejected:** treating a space as exactly one separator, which misses `mydoc` and reordered words;
  a fuzzy-score package, for the reason under Stage 1. The sort order is unchanged.
- **Paths:** a query with `\` stays literal, because the streaming folder match compares characters.

## Launch history (2026-12-30)

- **DPAPI (owner):** `CryptProtectData` through CsWin32, current-user scope. `ProtectedData` was
  rejected: a package for what the platform API does. Plain text from earlier versions is encrypted
  on the next start.

## Settings menu (2026-12-30)

- **Native menu:** `MenuFlyout` sizes to its items; the fixed-width panel of switches was larger than
  its content.
- **Busy cursor:** a menu window under a resting pointer shows it (microsoft-ui-xaml#12516), so the
  menu opens with an exclusion rectangle around the pointer. Constraining the menu to the window was
  rejected: the empty window is one row high.

## Uninstall (2026-12-30)

- **Stored data (owner):** a second uninstall action, skipped on upgrade, stops the installed programs
  and removes the index and each profile's files.
- **Deletion (custom code):** the action is elevated and users control their folders, so only known
  names are deleted, through a handle whose final path was checked. BCL deletion was rejected: it
  follows junctions in parent folders.
- **Limits:** the sign-in entry of a signed-out user stays (loading other hives was rejected), as do
  files in a redirected local app data folder.

## Installer icon (2026-12-30)

- **Shortcut and installed apps:** a setup project uses neither the target's icon by default, so both
  name the packaged `Spotlight.ico`.

## Icon format (2026-12-30)

- **Bitmap images in `Spotlight.ico`:** a setup project rewrites each icon directory entry from the
  image's bitmap header. PNG images came out as 13x256 with a meaningless color depth, so the Start
  menu entry showed the blank Windows icon. It also writes `biSizeImage` as zero, so the file does too,
  and CI can compare the installed copies byte for byte. The file grows from 32 KB to 313 KB.
- **Setup project only (owner):** its shortcut stays advertised and names the `.ico`, which it stores
  under an `.exe` name, although the Icon table documentation asks for EXE format there.
- **Rejected:** editing the built MSI with a script, to put the icon back or to add
  `DISABLEADVTSHORTCUTS` (tried in 42a340e).

## Commands and elevation (2026-12-30)

- **One action:** `ShellOpenAction` asks Explorer to start the item, with the `runas` verb when it is
  to run as administrator, so both paths stay as for any launch.
- **Command splitting (custom code):** the program and its arguments, which are passed on as typed.
  `CommandLineToArgvW` was rejected: it splits every argument and drops the quotes. Running the text
  through `cmd /c` was rejected: it opens a console for every program.
- **Command glyph (owner):** a `>` query swaps the magnifier for a Fluent chevron (`>`) of the same size and lists
  no row; the glyph shows that Enter runs the text. This gives up the row's right-click "Run as
  administrator" for commands; Shift+Enter still does it.
- **Command mode (owner):** the typed `>` is taken out of the box rather than hidden, so the caret and
  selection never cross an invisible character.

## App list (2026-12-30)

- **Headers as rows:** a letter is a row of the same list that cannot be selected or clicked. ListView
  grouping through `CollectionViewSource` was rejected: a second list source and item path beside the
  results, with more to keep trim-safe.
- **No item animations (owner):** the implicit show, hide and move animations of rows were removed.

## User apps only (2026-12-30)

- **Folders (owner):** taskbar pins, desktops and both Start menu folders. Quick Launch outside the
  pins is left out.
- **As apps:** each entry is listed as an app under its file name, so ranking, the letter list and
  the hiding of the same file from the file search work unchanged.
- **Limit:** an app with no file in these folders, such as most Store apps, is not listed.

## Command suggestions (2026-12-30)

- **Names (custom code):** programs on the search path and in `App Paths`. `SHAutoComplete` and
  `IAutoComplete2` were rejected: they attach to Win32 edit controls, not a XAML `TextBox`.
  `AutoSuggestBox` was rejected: it lists choices below the box and draws nothing behind the text.

## Window fade (2026-12-30)

- **Whole window (custom code):** the alpha of a layered window, stepped on each rendered frame.
  A composition animation on the root element was replaced: it left the backdrop to appear and
  vanish at once. `AnimateWindow` was rejected: its blend paints the window itself and does not
  suit XAML content.
- **System transitions off:** they would run on top of the fade.

## Windows key (2026-12-30)

- **Low-level keyboard hook (custom code, owner asked):** `RegisterHotKey` cannot take a lone Windows
  key. Raw input was rejected: it observes keys and cannot keep Start closed. A keyboard-hook package
  was rejected: a dependency for two Win32 calls the platform already offers.
- **Start menu:** the release is swallowed and sent again after the unassigned key `0xE8`.
- **Own thread:** a hook on a busy UI thread would delay all typing and be removed by Windows.
- **Limit:** elevated windows in front keep their keys from the hook; raising the app was rejected.

## Fixed window and scrolling (2026-12-30)

- **Stock scrolling (owner):** the `ListView`'s own scroller and bar. A drawn position outside the
  list and rounding to whole rows were removed: the position never appeared in CI.

## Library folders (2026-12-30)

- **Own source (owner asked):** six known folders matched in the app. A new category was rejected:
  it changes the protocol and the indexer. Re-ranking the indexer's candidates was rejected: a
  folder outside its first 64 would be missed.

## Open file location (2026-12-30)

- **`SHOpenFolderAndSelectItems`:** the shell's own call. `explorer.exe /select,` was rejected:
  its argument parsing breaks on some names.

## Shell links (2026-12-31)

- **A list in options (owner asked):** name, file and arguments, ranked with the apps. Reading the
  shell's Control Panel and Administrative Tools folders was rejected: they lack entries such as the
  advanced system properties and environment variables.
- **No `.url` or `.lnk` files:** writing shortcuts for the app to find was rejected: files to create,
  update and remove at uninstall.

## Windows tasks (2027-01-01)

- **The shell's All Tasks folder (owner asked for every task):** names, icons and the ways to start
  them come from Windows, in its language. Adding each to the list of links was rejected: hundreds of
  entries that differ between editions. The list stays for what the folder lacks.
- **Found again by listing the folder:** parsing a task's name back into an item was not relied on.
- **`ShellExecuteEx` with the item's ID list:** `IShellDispatch2.ShellExecute` takes a file name.

## Scroll indicator (2026-12-31)

- **Templates (owner asked):** the list's scroller keeps its behavior and is given a `ScrollBar`
  that is not one of its named parts, bound to its offset. The stock bar was rejected: it lies over
  the rows and widens under the pointer. Drawing the position from code was rejected: it has to
  find the scroller, and the earlier attempt was removed.

## One row per wheel notch (2026-12-31)

- **Wheel (owner asked, custom code):** the rows' panel takes the wheel and moves the scroller to the
  next row. The scroller's own step was rejected: it has no setting for its length.
- **Touch and touchpad:** the scroller's mandatory snap points.

## Release optimization (2027-01-01)

- **Speed, debugging support removed (owner asked for the maximum):** `src/Directory.Build.props`,
  so that tests keep stack traces and messages. A crash report has no managed stack trace.
- **`IlcInstructionSet` above the baseline:** rejected: the program would not start on a processor
  without those instructions.
- **`InvariantGlobalization`:** rejected: names in any language are sorted and matched.
- **Linker switches:** `/OPT:REF`, `/OPT:ICF` and no `/DEBUG` are already what the Native AOT build does.
- **Control-flow guard and CET:** left as they were; they are protections, not optimizations.

## Icon cache (2027-01-01)

- **Owner asked:** Windows tool icons appeared late and tasks opened slowly: each one listed the
  whole All Tasks folder again.
- **Stored pixels (custom code, `IconStore`):** the shell's own icon cache was not enough: it is
  asked only when a row appears. `System.Drawing` and image files per icon were rejected: a new
  dependency, and hundreds of small files.
- **DPAPI:** not used: the keys are hashes and the values are program icons.
- **Keeping shell items:** rejected: they belong to the thread that made them; item IDs do not.

## Listing results (2027-01-02)

- **One step (custom code, `ResultSteps`):** rows wait for every source, so the previous list is
  replaced once by a complete one.
- **A time limit on that wait:** rejected for a running indexer: a search past it changed the list
  twice, which looks like reordering without input. Kept (250 ms) while the indexer starts, which
  may wait at the UAC prompt.
- **Keeping the last answer's matching rows:** rejected: they answer another query, so the real
  answer swaps them out a moment later.
- **Listing each source as it answers:** rejected: the file rows leave and return at every keystroke.
- **Cost:** with files searched too, app rows appear when the file search answers. Enter does not
  wait: it lists what has answered and opens the first row.
