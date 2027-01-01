using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class ResultStepsTests
{
    private const int Limit = 8;

    private readonly TaskCompletionSource _hold = new();
    private readonly TaskCompletionSource<IReadOnlyList<SearchResult>> _files = new();

    [Fact]
    public async Task AnswersThatComeWithinTheHoldAreListedInOneStep()
    {
        await using var steps = Read([Answered("Tool", Category.App), _files.Task]);

        var step = steps.MoveNextAsync().AsTask();
        Assert.False(step.IsCompleted);
        _files.SetResult([Result("tool.exe", Category.LooseExecutable)]);

        Assert.True(await step);
        Assert.Equal(["Tool", "tool.exe"], Names(steps.Current));
        Assert.False(await steps.MoveNextAsync());
    }

    [Fact]
    public async Task WhileTheHoldLastsAnEarlierAnswerIsNotListedAlone()
    {
        await using var steps = Read([Answered("Tool", Category.App), Answered("Tools", Category.Folder), _files.Task]);

        var step = steps.MoveNextAsync().AsTask();
        Assert.False(step.IsCompleted);
        _files.SetResult([Result("tool.txt", Category.File)]);

        Assert.True(await step);
        Assert.Equal(["Tool", "Tools", "tool.txt"], Names(steps.Current));
        Assert.False(await steps.MoveNextAsync());
    }

    [Fact]
    public async Task ASlowSourceDoesNotKeepTheOthersOffTheList()
    {
        await using var steps = Read([Answered("Tool", Category.App), _files.Task]);

        var first = steps.MoveNextAsync().AsTask();
        _hold.SetResult();
        Assert.True(await first);
        Assert.Equal(["Tool"], Names(steps.Current));

        var second = steps.MoveNextAsync().AsTask();
        _files.SetResult([Result("tool.txt", Category.File)]);
        Assert.True(await second);
        Assert.Equal(["Tool", "tool.txt"], Names(steps.Current));
        Assert.False(await steps.MoveNextAsync());
    }

    [Fact]
    public async Task NothingIsListedBeforeThereIsARow()
    {
        await using var steps = Read([Task.FromResult<IReadOnlyList<SearchResult>>([]), _files.Task]);
        _hold.SetResult();

        var step = steps.MoveNextAsync().AsTask();
        Assert.False(step.IsCompleted);
        _files.SetResult([Result("tool.txt", Category.File)]);

        Assert.True(await step);
        Assert.Equal(["tool.txt"], Names(steps.Current));
        Assert.False(await steps.MoveNextAsync());
    }

    [Fact]
    public async Task ASupersededQueryListsNothingWhenItsHoldEnds()
    {
        using var superseded = new CancellationTokenSource();
        await using var steps = ResultSteps
            .ReadAsync(
                [Answered("Tool", Category.App), _files.Task], _hold.Task, Limit, new FileTypeOptions(), superseded.Token)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);

        var step = steps.MoveNextAsync().AsTask();
        await superseded.CancelAsync();
        _hold.SetResult();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => step);
    }

    private IAsyncEnumerator<IReadOnlyList<SearchResult>> Read(
        IReadOnlyList<Task<IReadOnlyList<SearchResult>>> answers) =>
        ResultSteps
            .ReadAsync(answers, _hold.Task, Limit, new FileTypeOptions(), TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);

    private static Task<IReadOnlyList<SearchResult>> Answered(string name, Category category) =>
        Task.FromResult<IReadOnlyList<SearchResult>>([Result(name, category)]);

    private static string[] Names(IReadOnlyList<SearchResult> results) =>
        [.. results.Select(result => result.Item.Name)];

    private static SearchResult Result(string name, Category category) =>
        new(new SearchItem(name, name, category), MatchKind.Prefix, IsNoisy: false, Frecency: 0);
}
