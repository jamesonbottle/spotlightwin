using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Windows.ApplicationModel.Resources;
using Spotlight.App.Icons;
using Spotlight.App.Launching;
using Spotlight.App.Options;
using Spotlight.App.Search;
using Spotlight.App.Settings;
using Spotlight.Core;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;

namespace Spotlight.App.ViewModels;

public sealed partial class SearchViewModel : ObservableObject, IDisposable
{
    private readonly IReadOnlyList<ISearchSource> _sources;
    private readonly IBrowseSource _browse;
    private readonly IReadOnlyList<IResultAction> _actions;
    private readonly ResultRowFactory _rows;
    private readonly ShellIcons _icons;
    private readonly FrecencyStore _history;
    private readonly Frecency _frecency;
    private readonly SearchOptions _search;
    private readonly FileTypeOptions _fileTypes;
    private readonly UiOptions _ui;
    private readonly TimeProvider _time;
    private readonly IIndexStatus _index;
    private readonly CommandNames _commands;
    private readonly UserSettings _settings;
    private string _typed = string.Empty;
    private readonly ResourceLoader _text = new();
    private readonly SavedStore _saved;
    private CancellationTokenSource _current = new();
    private Task _latest = Task.CompletedTask;
    private string _shownQuery = string.Empty;
    // What the sources after the apps last listed, and which rows on screen are still from before.
    private IReadOnlyList<SearchResult> _later = [];
    private readonly HashSet<SearchItem> _carried = [];
    // Run by Enter, never listed: the glyph in the query row stands for it.
    private ResultRow? _command;

    internal SearchViewModel(
        IReadOnlyList<ISearchSource> sources,
        IBrowseSource browse,
        IReadOnlyList<IResultAction> actions,
        ResultRowFactory rows,
        ShellIcons icons,
        FrecencyStore history,
        Frecency frecency,
        SearchOptions search,
        FileTypeOptions fileTypes,
        UiOptions ui,
        TimeProvider time,
        IIndexStatus index,
        CommandNames commands,
        SavedStore saved,
        UserSettings settings)
    {
        _settings = settings;
        _saved = saved;
        _sources = sources;
        _browse = browse;
        _actions = actions;
        _rows = rows;
        _icons = icons;
        _history = history;
        _frecency = frecency;
        _search = search;
        _fileTypes = fileTypes;
        _ui = ui;
        _time = time;
        _index = index;
        _commands = commands;
        index.Changed += OnIndexChanged;
        icons.CachingChanged += OnCachingChanged;
    }

    /// <summary>Raised before the rows change, while the old ones are still on screen.</summary>
    public event EventHandler? ListChanging;

    /// <summary>Raised once the rows and the message are up to date.</summary>
    public event EventHandler? ListChanged;

    public event EventHandler? HideRequested;

    public ObservableCollection<ResultRow> Rows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCommand), nameof(IsSearch), nameof(Placeholder))]
    public partial string Query { get; set; } = string.Empty;

    /// <summary>Changes to the list are animated while files are searched too.</summary>
    public bool AnimatesRows => !_settings.AppsOnly;

    public bool IsCommand => CommandLine.IsCommand(Query);

    public bool IsSearch => !IsCommand;

    public string Placeholder => _text.GetString(IsCommand ? "CommandPlaceholder" : "SearchPlaceholder");

    /// <summary>What is typed of a command, which the suggestion is drawn after.</summary>
    [ObservableProperty]
    public partial string SuggestionHead { get; set; } = string.Empty;

    /// <summary>The rest of the suggested program name; empty when there is none.</summary>
    [ObservableProperty]
    public partial string SuggestionTail { get; set; } = string.Empty;

    /// <summary>The command as the suggestion finishes it, or null.</summary>
    public string? Completion { get; private set; }

    [ObservableProperty]
    public partial int SelectedIndex { get; set; } = -1;

    /// <summary>Files are being indexed, or icons read for the first time.</summary>
    public bool IsIndexing => _index.IsIndexing || _icons.IsCaching;

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    /// <summary>Rows of results the window is high enough for; a longer list scrolls.</summary>
    public int MaxVisibleRows => _search.MaxResults;

    /// <summary>Moves to the next row in that direction that is not a heading.</summary>
    public void MoveSelection(int delta)
    {
        for (var index = SelectedIndex + delta; index >= 0 && index < Rows.Count; index += delta)
        {
            if (Rows[index].IsEntry)
            {
                // A row the user moved to is theirs, even one still left from the query before.
                _carried.Remove(Rows[index].Result.Item);
                SelectedIndex = index;
                return;
            }
        }
    }

    /// <param name="typed">The box's own text: a space after the name ends the suggestion.</param>
    public async void Suggest(string typed)
    {
        ArgumentNullException.ThrowIfNull(typed);

        _typed = typed;
        SetSuggestion(typed, null);
        if (!IsCommand)
        {
            return;
        }

        var names = await _commands.GetAsync();
        // More may have been typed while the names were read.
        if (_typed == typed && IsCommand)
        {
            SetSuggestion(typed, CommandCompletion.Find(typed, names, _commands.Preferred));
        }
    }

    public bool CanRunAsAdmin(ResultRow row) => ActionFor(row, ActionKind.RunAsAdmin) is not null;

    public bool CanOpenLocation(ResultRow row) => ActionFor(row, ActionKind.OpenLocation) is not null;

    public Task OpenLocationAsync(ResultRow row) => ExecuteAsync(row, ActionKind.OpenLocation);

    /// <summary>Opens the given row, or else runs the command or opens the selected row.</summary>
    public async Task OpenAsync(ResultRow? row = null)
    {
        if (row is null)
        {
            await AcceptSuggestionAsync();
            if (!await SettleAsync(Selected))
            {
                return;
            }

            row = _command ?? Selected();
        }

        await ExecuteAsync(row, ActionKind.Open);
    }

    public Task RunAsAdminAsync(ResultRow row) => ExecuteAsync(row, ActionKind.RunAsAdmin);

    public async Task RunFirstAsAdminAsync()
    {
        await AcceptSuggestionAsync();
        if (await SettleAsync(FirstEntry))
        {
            await ExecuteAsync(_command ?? FirstEntry(), ActionKind.RunAsAdmin);
        }
    }

    public bool IsSaved(ResultRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        return _saved.Contains(row.Result.Item);
    }

    public async Task ToggleSavedAsync(ResultRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        try
        {
            var saving = _saved.ToggleAsync(row.Result.Item, CancellationToken.None);
            // The pinned part is on screen only while nothing is typed.
            if (Query.Length == 0)
            {
                _ = _latest = RunAsync(Query, refresh: true);
            }

            await saving;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            SetMessage(_text.GetString("SavedNotStored"));
        }
    }

    public Task LoadIconAsync(ResultRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        return row.LoadIconAsync(_icons);
    }

    /// <summary>Lists the apps afresh, from the top, while nothing is typed.</summary>
    public void Reload()
    {
        _commands.RefreshIfStale();
        // Rows of the app list are kept across summons, so what a launch marked is cleared here.
        foreach (var row in Rows)
        {
            row.IsLaunching = false;
        }

        _command?.IsLaunching = false;

        if (Query.Length == 0)
        {
            _ = _latest = RunAsync(Query, refresh: false);
        }
    }

    /// <summary>Runs what is typed again, after a change to what is listed.</summary>
    public void Refresh() => _ = _latest = RunAsync(Query, refresh: false);

    private void SetSuggestion(string typed, string? name)
    {
        var tail = name is null ? string.Empty : name[typed.Length..];
        Completion = name;
        SuggestionHead = tail.Length > 0 ? typed : string.Empty;
        SuggestionTail = tail;
    }

    // A key that runs a command runs the suggested name. Asked for here: the names may still be
    // on their way when the key comes.
    private async Task AcceptSuggestionAsync()
    {
        if (!IsCommand)
        {
            return;
        }

        var typed = _typed;
        var names = await _commands.GetAsync();
        if (_typed == typed && IsCommand
            && CommandCompletion.Find(typed, names, _commands.Preferred) is { } name)
        {
            Query = CommandLine.Prefix + name;
        }
    }

    private ResultRow? Selected() => SelectedIndex >= 0 && SelectedIndex < Rows.Count ? Rows[SelectedIndex] : null;

    private ResultRow? FirstEntry() => Rows.FirstOrDefault(row => row.IsEntry);

    // Rows left from an earlier query must not be what a key opens.
    private async Task<bool> SettleAsync(Func<ResultRow?> target)
    {
        if (_shownQuery != Query || (target() is { } row && _carried.Contains(row.Result.Item)))
        {
            await _latest;
        }

        return _shownQuery == Query;
    }

    private IResultAction? ActionFor(ResultRow row, ActionKind kind) =>
        _actions.FirstOrDefault(action => action.Kind == kind && action.CanExecute(row.Result.Item));

    private async Task ExecuteAsync(ResultRow? row, ActionKind kind)
    {
        if (row is null || row.IsLaunching || ActionFor(row, kind) is not { } action)
        {
            return;
        }

        var item = row.Result.Item;
        var query = Query;
        row.IsLaunching = true;
        try
        {
            await action.ExecuteAsync(item, CancellationToken.None);
        }
        catch (Win32Exception)
        {
            row.IsLaunching = false;
            SetMessage(_text.GetString("OpenFailed"));
            return;
        }

        if (!action.DismissesWindow)
        {
            row.IsLaunching = false;
            await (_latest = RunAsync(query, refresh: true));
            return;
        }

        HideRequested?.Invoke(this, EventArgs.Empty);
        // Commands are not listed again, so nothing is kept of them. Showing a file is not using it.
        if (item.IsCommand || kind == ActionKind.OpenLocation)
        {
            return;
        }

        _frecency.RecordLaunch(item.Id, _time.GetUtcNow());
        try
        {
            await _history.SaveAsync(CancellationToken.None);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            // The program is open; losing one history entry is harmless.
        }
    }

    public void Dispose()
    {
        _index.Changed -= OnIndexChanged;
        _icons.CachingChanged -= OnCachingChanged;
        _current.Cancel();
        _current.Dispose();
    }

    async partial void OnQueryChanged(string value) => await (_latest = RunAsync(value, refresh: false));

    private void OnCachingChanged(object? sender, EventArgs e) => OnPropertyChanged(nameof(IsIndexing));

    private async void OnIndexChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsIndexing));
        await (_latest = RunAsync(Query, refresh: true));
    }

    /// <param name="refresh">
    /// The same query again: the list changes once, at the end, and the selection stays on its item.
    /// </param>
    private async Task RunAsync(string query, bool refresh)
    {
        // The new source is in place before anything is awaited, so a later keystroke cancels this one.
        var previous = _current;
        _current = new CancellationTokenSource();
        var cancellation = _current.Token;

        try
        {
            using (previous)
            {
                await previous.CancelAsync();
            }

            cancellation.ThrowIfCancellationRequested();
            await SearchAsync(query, refresh, cancellation);
        }
        catch (OperationCanceledException)
        {
            // A newer keystroke took over.
        }
        catch (Exception exception) when (exception is System.Runtime.InteropServices.COMException or IOException)
        {
            SetMessage(_text.GetString("SearchFailed"));
        }
    }

    private async Task SearchAsync(string query, bool refresh, CancellationToken cancellation)
    {
        // Before anything is typed only apps are listed; no other source is asked.
        if (query.Length == 0)
        {
            var apps = await _browse.ListAsync(cancellation);
            cancellation.ThrowIfCancellationRequested();
            _later = [];
            Show(query, BrowseRows(apps), string.Empty, keepSelection: refresh);
            return;
        }

        if (CommandLine.IsCommand(query))
        {
            var text = CommandLine.TextOf(query);
            var command = text.Length == 0
                ? null
                : _rows.Create(new SearchItem("command:", text, Category.LooseExecutable) { IsCommand = true });
            _later = [];
            Show(query, [], string.Empty, keepSelection: false, command);
            return;
        }

        var pending = _sources
            .Select(source => source.SearchAsync(query, _search.MaxResults, cancellation).AsTask())
            .ToList();
        // Sources are in rank order: apps render first, later ones only append below.
        IReadOnlyList<SearchResult> shown = [];
        // While files are searched, theirs stay until the new ones are in: none leaves only to return.
        var kept = AnimatesRows ? _later : [];
        var ofApps = 0;
        for (var index = 0; index < pending.Count; index++)
        {
            var results = await pending[index];
            cancellation.ThrowIfCancellationRequested();
            shown = ResultMerge.Append(shown, results, _search.MaxResults, _fileTypes);
            if (index == 0)
            {
                ofApps = shown.Count;
            }

            var last = index == pending.Count - 1;
            var listed = last ? shown : ResultMerge.Append(shown, kept, _search.MaxResults, _fileTypes);
            if (last || (listed.Count > 0 && !refresh))
            {
                var message = listed.Count == 0 ? _text.GetString("NoResults") : string.Empty;
                Show(query, listed.Select(_rows.Create).ToArray(), message, keepSelection: refresh || _shownQuery == query);
                _carried.UnionWith(listed.Skip(shown.Count).Select(result => result.Item));
            }
        }

        _later = shown.Skip(ofApps).ToArray();
    }

    private ResultRow[] BrowseRows(IReadOnlyList<SearchItem> apps)
    {
        var saved = _saved.Items;
        var now = _time.GetUtcNow();
        var frequent = _settings.MostUsedFirst
            ? PinnedList.MostUsed(apps, saved, app => _frecency.Score(app.Id, now), _search.MostUsedApps)
            : [];
        var titles = new ListTitles(
            _text.GetString("PinnedHeader"), _text.GetString("MostUsedHeader"), _text.GetString("AllHeader"));
        return PinnedList.Arrange(saved, frequent, apps, titles).Select(_rows.Create).ToArray();
    }

    private void Show(
        string query, IReadOnlyList<ResultRow> rows, string message, bool keepSelection, ResultRow? command = null)
    {
        _shownQuery = query;
        _command = command;
        // A row that was only left over from before does not hold the selection.
        var selected = keepSelection && Selected() is { } current && !_carried.Contains(current.Result.Item)
            ? current
            : null;
        _carried.Clear();
        ListChanging?.Invoke(this, EventArgs.Empty);
        ListSync.Apply(Rows, rows, ResultRow.Same);

        var index = selected is null ? -1 : Rows.IndexOf(selected);
        if (index < 0)
        {
            // The first row that is not a heading; -1 when there are no rows.
            index = Rows.TakeWhile(row => row.IsHeader).Count();
            index = index < Rows.Count ? index : -1;
        }

        SelectedIndex = index;
        SetMessage(message);
    }

    private void SetMessage(string message)
    {
        Message = message;
        ListChanged?.Invoke(this, EventArgs.Empty);
    }
}
