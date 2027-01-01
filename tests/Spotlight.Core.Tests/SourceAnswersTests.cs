using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class SourceAnswersTests
{
    private const int Limit = 8;
    private const int Apps = 0;
    private const int Files = 1;

    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly SourceAnswers _answers = new(
        2,
        new Ranker(
            new CategoryCatalog(new FileTypeOptions()),
            new NoiseFilter(new NoiseOptions()),
            new Frecency(new RankingOptions()),
            SortKey.CreateDefault()),
        new FileTypeOptions());

    [Fact]
    public void AFileRowThatStillMatchesStaysWhileTheFilesAreSearched()
    {
        var app = Result("Reports", Category.App);
        var kept = Result("report.txt", Category.File);
        var dropped = Result("repo.txt", Category.File);
        _answers.Record(Files, [dropped, kept]);
        var shown = new ObservableCollection<SearchItem>([app.Item, dropped.Item, kept.Item]);
        var removed = new List<SearchItem>();
        shown.CollectionChanged += (_, change) =>
        {
            if (change.Action == NotifyCollectionChangedAction.Remove)
            {
                removed.AddRange(change.OldItems!.Cast<SearchItem>());
            }
        };

        // One letter more: the apps answer first, then the files.
        Show(shown, _answers.Extend([app], Files, "repor", Limit, Now));
        Show(shown, [app, Result("report.txt", Category.File)]);

        Assert.Equal([dropped.Item], removed);
        Assert.Equal([app.Item, kept.Item], shown);
    }

    [Fact]
    public void ASourceThatHasAnsweredKeepsNothing()
    {
        _answers.Record(Apps, [Result("Paint", Category.App)]);
        _answers.Record(Files, [Result("pack.txt", Category.File)]);

        var listed = _answers.Extend([], Files, "pa", Limit, Now);

        Assert.Equal(["pack.txt"], listed.Select(result => result.Item.Name));
    }

    [Fact]
    public void KeptRowsAreRankedForTheNewQuery()
    {
        _answers.Record(Files, [Result("a notes.txt", Category.File), Result("notes.txt", Category.File)]);

        var listed = _answers.Extend([], Files, "notes", Limit, Now);

        Assert.Equal(["notes.txt", "a notes.txt"], listed.Select(result => result.Item.Name));
    }

    [Fact]
    public void KeptRowsOnlyFillWhatIsLeftAndANoticeStays()
    {
        var notice = new SearchResult(
            new SearchItem("notice", "Needs admin", Category.File) { IsNotice = true }, MatchKind.None, false, 0);
        _answers.Record(Files, [Result("tool.txt", Category.File), notice]);

        var listed = _answers.Extend([Result("Tool", Category.App)], Files, "tool", 2, Now);

        Assert.Equal(["Tool", "Needs admin"], listed.Select(result => result.Item.Name));
    }

    [Fact]
    public void NothingIsKeptOnceForgotten()
    {
        _answers.Record(Files, [Result("report.txt", Category.File)]);

        _answers.Forget();

        Assert.Empty(_answers.Extend([], Files, "report", Limit, Now));
    }

    private static void Show(ObservableCollection<SearchItem> shown, IReadOnlyList<SearchResult> results) =>
        ListSync.Apply(shown, results.Select(result => result.Item).ToArray(), (x, y) => x == y);

    private static SearchResult Result(string name, Category category) =>
        new(new SearchItem(name, name, category), MatchKind.Prefix, IsNoisy: false, Frecency: 0);
}
