using System.Collections.ObjectModel;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class ListAndMergeTests
{
    [Theory]
    [InlineData("abc", "abc")]
    [InlineData("abc", "cab")]
    [InlineData("abc", "xbyz")]
    [InlineData("abcd", "")]
    [InlineData("", "ab")]
    public void SyncEndsWithTheWantedList(string before, string after)
    {
        var shown = new ObservableCollection<char>(before);

        ListSync.Apply(shown, after.ToCharArray(), (x, y) => x == y);

        Assert.Equal(after, new string([.. shown]));
    }

    [Fact]
    public void NoticeSurvivesAFullList()
    {
        static SearchResult Row(string id, bool notice = false) =>
            new(new SearchItem(id, id, Category.File) { IsNotice = notice }, MatchKind.Prefix, false, 0);

        var merged = ResultMerge.Append([Row("a"), Row("b")], [Row("n", notice: true)], 2, new FileTypeOptions());

        Assert.Equal(["a", "n"], merged.Select(result => result.Item.Id));
    }

    [Fact]
    public void LateFilesAppendBelowWithoutMovingShownRows()
    {
        var app = Result("app", "Tool", Category.App, target: @"C:\tool.exe");
        var duplicate = Result("dup", "tool.exe", Category.LooseExecutable, @"C:\tool.exe");
        var first = Result("a", "tool.txt", Category.File, @"C:\tool.txt");
        var second = Result("b", "tools.txt", Category.File, @"C:\tools.txt");

        var merged = ResultMerge.Append([app], [duplicate, first, second], 2, new FileTypeOptions());

        Assert.Equal(["app", "a"], merged.Select(result => result.Item.Id));
    }

    [Fact]
    public void RowsKeptFromTheQueryBeforeGoBelowTheNewApps()
    {
        var app = Result("app", "Tool", Category.App, target: @"C:\tool.exe");
        var covered = Result("dup", "tool.exe", Category.LooseExecutable, @"C:\tool.exe");
        var kept = Result("a", "tool.txt", Category.File, @"C:\tool.txt");

        var merged = ResultMerge.Append([app], [covered, kept], 8, new FileTypeOptions());

        Assert.Equal(["app", "a"], merged.Select(result => result.Item.Id));
    }

    [Fact]
    public void AnEntryAlreadyShownIsNotAddedAgain()
    {
        var library = Result(@"E:\Downloads", "Downloads", Category.Folder, @"E:\Downloads");
        var shortcut = Result("s", "Downloads.lnk", Category.LooseExecutable, @"C:\Links\Downloads.lnk");
        var again = Result(@"e:\downloads", "Downloads", Category.Folder, @"e:\downloads");

        var merged = ResultMerge.Append([library], [shortcut, again], 8, new FileTypeOptions());

        Assert.Equal([@"E:\Downloads", "s"], merged.Select(result => result.Item.Id));
    }

    [Theory]
    [InlineData("a.txt", Category.File, @"C:\a.txt", true)]
    [InlineData("a.exe", Category.LooseExecutable, @"C:\a.exe", true)]
    [InlineData("a", Category.Folder, @"C:\a", false)]
    [InlineData("App", Category.App, @"C:\app.lnk", false)]
    [InlineData("Notice", Category.File, "", false)]
    public void OffersTheLocationOfFilesOnly(string name, Category category, string path, bool expected) =>
        Assert.Equal(expected, FileLocation.Offers(new SearchItem(name, name, category, path)));

    [Theory]
    [InlineData(@"C:\short", 20, @"C:\short")]
    [InlineData(@"C:\aaaa\bbbb\cccc", 9, "C:\\a\u2026cccc")]
    public void TrimsPathsInTheMiddle(string path, int max, string expected) =>
        Assert.Equal(expected, PathText.TrimMiddle(path, max));

    [Theory]
    [InlineData("a.PNG", Category.File, "GlyphImage")]
    [InlineData("a.txt", Category.File, "GlyphFile")]
    [InlineData("a.zip", Category.Folder, "GlyphFolder")]
    public void PicksGlyphByCategoryAndType(string name, Category category, string expected) =>
        Assert.Equal(
            expected,
            new CategoryCatalog(new FileTypeOptions()).GlyphKeyFor(new SearchItem(name, name, category)));

    [Fact]
    public void LaunchHistorySurvivesExportAndImport()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var saved = new Frecency(new RankingOptions());
        saved.RecordLaunch("a", now);

        var loaded = new Frecency(new RankingOptions());
        loaded.Import(saved.Export());

        Assert.Equal(1.0, loaded.Score("a", now), 6);
    }

    private static SearchResult Result(string id, string name, Category category, string path = "", string? target = null) =>
        new(new SearchItem(id, name, category, path, target), MatchKind.Prefix, IsNoisy: false, Frecency: 0);
}
