using Microsoft.Windows.ApplicationModel.Resources;
using Spotlight.App.Settings;
using Spotlight.Contracts;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;

namespace Spotlight.App.Search;

/// <summary>Files and folders from the indexer, re-ranked with launch history.</summary>
internal sealed class FileSearchSource(
    IndexerConnection connection,
    UserSettings settings,
    Frecency frecency,
    SearchOptions options,
    TimeProvider time) : ISearchSource
{
    public const string RetryId = "notice:elevation";

    private readonly IComparer<SearchResult> _order = SortKey.CreateDefault();
    private readonly ResourceLoader _text = new();

    public async ValueTask<IReadOnlyList<SearchResult>> SearchAsync(
        string query, int limit, CancellationToken cancellationToken)
    {
        // The indexer is not even started while only apps are searched.
        if (settings.AppsOnly)
        {
            return [];
        }

        // A second attempt covers an indexer that left, idle, as this request was made.
        for (var attempt = 0; ; attempt++)
        {
            // Waits out the UAC prompt; app results are already on screen. Retrying is the user's choice.
            if (!connection.IsUnavailable)
            {
                await connection.ConnectAsync().WaitAsync(cancellationToken);
            }

            if (connection.Service is not { } service)
            {
                return Unavailable();
            }

            try
            {
                return Rank(await service.SearchAsync(query, options.FileCandidates, cancellationToken), limit);
            }
            catch (Exception exception) when (IndexerConnection.IsPipeFailure(exception))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (attempt > 0)
                {
                    connection.Lose();
                    return Unavailable();
                }

                connection.Reset();
            }
        }
    }

    private IReadOnlyList<SearchResult> Rank(IReadOnlyList<FileHit> hits, int limit)
    {
        var now = time.GetUtcNow();

        // Twice the rows, so that entries an app already stands for leave no gap.
        var best = new TopN<SearchResult>(limit * 2, _order);
        foreach (var hit in hits)
        {
            var item = new SearchItem(hit.Path, hit.Name, hit.Category, hit.Path) { IsIndexed = true };
            best.Add(new SearchResult(item, hit.Match, hit.IsNoisy, frecency.Score(item.Id, now)));
        }

        return best.ToSortedList();
    }

    private SearchResult[] Unavailable()
    {
        var item = new SearchItem(RetryId, _text.GetString("FilesNeedAdmin"), Category.File) { IsNotice = true };
        return [new SearchResult(item, MatchKind.None, IsNoisy: false, Frecency: 0)];
    }
}
