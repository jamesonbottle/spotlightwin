using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Xunit;

namespace Spotlight.Core.Tests;

/// <summary>The invariants of CLAUDE.md section 7.</summary>
public sealed class RankingInvariantTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly Frecency _frecency = new(new RankingOptions());
    private readonly Ranker _ranker;

    public RankingInvariantTests()
    {
        var fileTypes = new FileTypeOptions();
        _ranker = new Ranker(
            new CategoryCatalog(fileTypes),
            new NoiseFilter(new NoiseOptions()),
            _frecency,
            SortKey.CreateDefault());
    }

    [Fact]
    public void MatchingAppIsAboveEveryFile()
    {
        var app = new SearchItem("app", "Uninstall my code editor", Category.App);
        var file = File(@"C:\code", Category.LooseExecutable);
        for (var launch = 0; launch < 100; launch++)
        {
            _frecency.RecordLaunch(file.Id, Now);
        }

        Assert.Equal(["app", file.Id], Rank("code", file, app));
    }

    [Fact]
    public void OrderFollowsTheSortKey()
    {
        SearchItem[] expected =
        [
            new("app", "Log Viewer", Category.App),
            File(@"C:\a\log.exe", Category.LooseExecutable),
            File(@"C:\a\log", Category.Folder),
            File(@"C:\a\log", Category.File, "used"),
            File(@"C:\a\log", Category.File, "exact"),
            File(@"C:\a\logs.txt", Category.File),
            File(@"C:\a\logfile.txt", Category.File),
            File(@"C:\b\a\logfile.txt", Category.File),
            File(@"C:\c\a\logfile.txt", Category.File),
            File(@"C:\a\my log.txt", Category.File),
            File(@"C:\a\catalog.txt", Category.File),
            File(@"C:\Temp\log", Category.File),
        ];
        _frecency.RecordLaunch("used", Now);

        Assert.Equal(expected.Select(item => item.Id), Rank("log", [.. expected.Reverse()]));
    }

    [Fact]
    public void SameInputGivesSameOrder()
    {
        SearchItem[] items =
        [
            new("b", "Same", Category.App),
            new("a", "Same", Category.App),
            File(@"C:\x\same", Category.File),
            File(@"C:\y\same", Category.File),
        ];

        Assert.Equal(Rank("same", items), Rank("same", [.. items.Reverse()]));
    }

    [Fact]
    public void ScatteredCharactersMatchAppsOnly() =>
        Assert.Equal(["app"], Rank("ntpd", File(@"C:\notepad.txt", Category.File), new("app", "Notepad", Category.App)));

    [Fact]
    public void LimitKeepsTheBest() =>
        Assert.Equal(
            ["app"],
            _ranker.Rank([File(@"C:\a", Category.File), new("app", "a", Category.App)], "a", 1, Now)
                .Select(result => result.Item.Id));

    [Theory]
    [InlineData(@"C:\Program Files\Chrome\CHROME.exe", true)]
    [InlineData(@"C:\Users\u\Desktop\Google Chrome.lnk", true)]
    [InlineData(@"C:\other\chrome.exe", false)]
    [InlineData(@"C:\Users\u\Desktop\Chrome work.lnk", false)]
    [InlineData(@"C:\Users\u\Google Chrome.txt", false)]
    public void RemovesWhatAnAppAlreadyRepresents(string path, bool expected)
    {
        var apps = new AppRepresentation(
            [new("app", "Google Chrome", Category.App, TargetPath: @"C:\Program Files\Chrome\chrome.exe")],
            new FileTypeOptions());
        var name = path[(path.LastIndexOf('\\', StringComparison.Ordinal) + 1)..];

        Assert.Equal(expected, apps.Covers(new SearchItem(path, name, Category.File, path)));
    }

    private static SearchItem File(string path, Category category, string? id = null) =>
        new(id ?? path + category, path[(path.LastIndexOf('\\', StringComparison.Ordinal) + 1)..], category, path);

    private string[] Rank(string query, params SearchItem[] items) =>
        _ranker.Rank(items, query, items.Length, Now).Select(result => result.Item.Id).ToArray();
}
