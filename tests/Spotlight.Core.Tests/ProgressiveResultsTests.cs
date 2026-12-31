using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class ProgressiveResultsTests
{
    private readonly TaskCompletionSource<IReadOnlyList<SearchResult>> _files = new();
    private readonly TaskCompletionSource _patience = new();

    [Fact]
    public async Task FilesThatAnswerInTimeAreDrawnWithTheApps()
    {
        await using var states = Merge(_patience.Task);

        var first = states.MoveNextAsync().AsTask();
        Assert.False(first.IsCompleted);
        _files.SetResult(Results("file"));

        Assert.True(await first);
        Assert.Equal(["app", "file"], Ids(states.Current));
        Assert.False(await states.MoveNextAsync());
    }

    [Fact]
    public async Task AppsAreDrawnAloneOnceTheWaitIsOver()
    {
        await using var states = Merge(_patience.Task);

        var first = states.MoveNextAsync().AsTask();
        _patience.SetResult();

        Assert.True(await first);
        Assert.Equal(["app"], Ids(states.Current));
        _files.SetResult(Results("file"));
        Assert.True(await states.MoveNextAsync());
        Assert.Equal(["app", "file"], Ids(states.Current));
    }

    [Fact]
    public async Task ARefreshedListIsGivenWhole()
    {
        await using var states = Merge(patience: null);

        var first = states.MoveNextAsync().AsTask();
        Assert.False(first.IsCompleted);
        _files.SetResult(Results("file"));

        Assert.True(await first);
        Assert.Equal(["app", "file"], Ids(states.Current));
        Assert.False(await states.MoveNextAsync());
    }

    private IAsyncEnumerator<IReadOnlyList<SearchResult>> Merge(Task? patience) =>
        ProgressiveResults.MergeAsync(
                [Task.FromResult(Results("app")), _files.Task], patience, 8, new FileTypeOptions())
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);

    private static IReadOnlyList<SearchResult> Results(string id) =>
        [new(new SearchItem(id, id, Category.File), MatchKind.Prefix, IsNoisy: false, Frecency: 0)];

    private static IEnumerable<string> Ids(IReadOnlyList<SearchResult> results) =>
        results.Select(result => result.Item.Id);
}
