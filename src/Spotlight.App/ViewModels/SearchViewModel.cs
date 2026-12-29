using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Windows.ApplicationModel.Resources;
using Spotlight.App.Launching;
using Spotlight.App.Options;
using Spotlight.Core;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;

namespace Spotlight.App.ViewModels;

public sealed partial class SearchViewModel : ObservableObject, IDisposable
{
    private readonly IReadOnlyList<ISearchSource> _sources;
    private readonly IReadOnlyList<IResultAction> _actions;
    private readonly ResultRowFactory _rows;
    private readonly FrecencyStore _history;
    private readonly Frecency _frecency;
    private readonly SearchOptions _search;
    private readonly FileTypeOptions _fileTypes;
    private readonly UiOptions _ui;
    private readonly TimeProvider _time;
    private readonly ResourceLoader _text = new();
    private CancellationTokenSource _current = new();

    internal SearchViewModel(
        IReadOnlyList<ISearchSource> sources,
        IReadOnlyList<IResultAction> actions,
        ResultRowFactory rows,
        FrecencyStore history,
        Frecency frecency,
        SearchOptions search,
        FileTypeOptions fileTypes,
        UiOptions ui,
        TimeProvider time)
    {
        _sources = sources;
        _actions = actions;
        _rows = rows;
        _history = history;
        _frecency = frecency;
        _search = search;
        _fileTypes = fileTypes;
        _ui = ui;
        _time = time;
    }

    /// <summary>Raised once the window height may have to change.</summary>
    public event EventHandler? LayoutChanged;

    public event EventHandler? HideRequested;

    public ObservableCollection<ResultRow> Rows { get; } = [];

    [ObservableProperty]
    public partial string Query { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int SelectedIndex { get; set; } = -1;

    [ObservableProperty]
    public partial bool IsSearching { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    /// <summary>Rows the window must make room for, the message row included.</summary>
    public int VisibleRows => Rows.Count + (Message.Length > 0 ? 1 : 0);

    public void MoveSelection(int delta)
    {
        if (Rows.Count > 0)
        {
            SelectedIndex = Math.Clamp(SelectedIndex + delta, 0, Rows.Count - 1);
        }
    }

    public async Task OpenAsync(ResultRow? row = null)
    {
        row ??= SelectedIndex >= 0 && SelectedIndex < Rows.Count ? Rows[SelectedIndex] : null;
        if (row is null || row.IsLaunching)
        {
            return;
        }

        var item = row.Result.Item;
        var action = _actions.FirstOrDefault(candidate => candidate.CanExecute(item));
        if (action is null)
        {
            return;
        }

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

        _frecency.RecordLaunch(item.Id, _time.GetUtcNow());
        HideRequested?.Invoke(this, EventArgs.Empty);
        try
        {
            await _history.SaveAsync(CancellationToken.None);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The program is open; losing one history entry is harmless.
        }
    }

    public void Dispose()
    {
        _current.Cancel();
        _current.Dispose();
    }

    async partial void OnQueryChanged(string value)
    {
        await _current.CancelAsync();
        _current.Dispose();
        _current = new CancellationTokenSource();
        var cancellation = _current.Token;

        try
        {
            await SearchAsync(value, cancellation);
        }
        catch (OperationCanceledException)
        {
            // A newer keystroke took over.
        }
        catch (Exception exception) when (exception is System.Runtime.InteropServices.COMException or IOException)
        {
            IsSearching = false;
            SetMessage(_text.GetString("SearchFailed"));
        }
    }

    private async Task SearchAsync(string query, CancellationToken cancellation)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            IsSearching = false;
            Show([], string.Empty, keepSelection: false);
            return;
        }

        var pending = _sources
            .Select(source => source.SearchAsync(query, _search.MaxResults, cancellation).AsTask())
            .ToList();
        var all = Task.WhenAll(pending);
        if (await Task.WhenAny(all, Task.Delay(_ui.SlowSearchThreshold, cancellation)) != all)
        {
            cancellation.ThrowIfCancellationRequested();
            IsSearching = true;
        }

        // Sources are in rank order: apps render first, later ones only append below.
        IReadOnlyList<SearchResult> shown = [];
        for (var index = 0; index < pending.Count; index++)
        {
            var results = await pending[index];
            cancellation.ThrowIfCancellationRequested();
            shown = ResultMerge.Append(shown, results, _search.MaxResults, _fileTypes);
            var last = index == pending.Count - 1;
            if (shown.Count > 0 || last)
            {
                IsSearching = !last;
                Show(shown, shown.Count == 0 ? _text.GetString("NoResults") : string.Empty, keepSelection: index > 0);
            }
        }
    }

    private void Show(IReadOnlyList<SearchResult> results, string message, bool keepSelection)
    {
        var selected = keepSelection && SelectedIndex >= 0 && SelectedIndex < Rows.Count ? Rows[SelectedIndex] : null;
        ListSync.Apply(Rows, results.Select(_rows.Create).ToArray(), ResultRow.Same);
        var index = selected is null ? -1 : Rows.IndexOf(selected);
        SelectedIndex = Rows.Count == 0 ? -1 : Math.Max(index, 0);
        SetMessage(message);
    }

    private void SetMessage(string message)
    {
        Message = message;
        LayoutChanged?.Invoke(this, EventArgs.Empty);
    }
}
