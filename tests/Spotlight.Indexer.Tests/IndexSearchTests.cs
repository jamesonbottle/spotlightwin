using Spotlight.Core;
using Spotlight.Core.Matching;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Spotlight.Indexer.Index;
using Spotlight.Indexer.Ntfs;
using Xunit;

namespace Spotlight.Indexer.Tests;

public sealed class IndexSearchTests
{
    private const ulong Root = 5;

    private readonly VolumeIndex _volume = new(new VolumeInfo(@"X:\", 1, IsNtfs: true));
    private readonly IndexSearch _search = new(
        new CategoryCatalog(new FileTypeOptions()),
        new NoiseFilter(new NoiseOptions()),
        SortKey.CreateDefault());

    private ulong _next = 100;

    private ulong Add(string name, ulong parent = Root, bool isDirectory = false)
    {
        _volume.Records.Upsert(_next, parent, name, isDirectory);
        return _next++;
    }

    private string[] Find(string query, int limit = 8) =>
        [.. _search.Search([_volume], query, limit, TestContext.Current.CancellationToken)
            .Select(result => result.Item.Path)];

    [Fact]
    public void AnEmptyQueryFindsNothing()
    {
        Add("note.txt");

        Assert.Empty(Find(string.Empty));
    }

    [Fact]
    public void OrdersByCategoryThenNoiseThenMatch()
    {
        var modules = Add("node_modules", isDirectory: true);
        Add("note.txt", modules);
        Add("my note.txt");
        Add("note.txt");
        Add("notes", isDirectory: true);
        Add("note.exe");

        Assert.Equal(
            [@"X:\note.exe", @"X:\notes", @"X:\note.txt", @"X:\my note.txt", @"X:\node_modules\note.txt"],
            Find("note"));
    }

    [Fact]
    public void RecentShortcutRanksAsAFile()
    {
        var windows = Add("Windows", isDirectory: true);
        var recent = Add("Recent", windows, isDirectory: true);
        Add("plan.lnk", recent);
        Add("plan.txt");

        Assert.Equal([@"X:\plan.txt", @"X:\Windows\Recent\plan.lnk"], Find("plan"));
    }

    [Fact]
    public void KeepsTheBestOfManyMatches()
    {
        for (var index = 0; index < 5000; index++)
        {
            Add($"report-{index:D4}-long-name.txt");
        }

        Add("report.txt");

        var found = Find("report", limit: 3);

        Assert.Equal(3, found.Length);
        Assert.Equal(@"X:\report.txt", found[0]);
    }

    [Fact]
    public void ASpaceFindsNamesSplitByAnyFilenameCharacter()
    {
        Add("my_doc.txt");
        Add("my.doc.txt");
        Add("my-doc.txt");
        Add("doc for my cat.txt");
        Add("my cat.txt");

        Assert.Equal(
            [@"X:\my-doc.txt", @"X:\my.doc.txt", @"X:\my_doc.txt", @"X:\doc for my cat.txt"],
            Find("my doc"));
    }

    [Fact]
    public void SeparatorInQueryMatchesPaths()
    {
        var docs = Add("docs", isDirectory: true);
        Add("plan.txt", docs);
        Add("plan.txt");

        Assert.Equal([@"X:\docs\plan.txt"], Find(@"docs\pl"));
    }

    [Fact]
    public void PathQueryMatchesInsideAndAtTheEndOfFolders()
    {
        var work = Add("work", isDirectory: true);
        var old = Add("old", work, isDirectory: true);
        Add("a.txt", old);

        Assert.Equal([@"X:\work\old", @"X:\work\old\a.txt"], Find(@"work\old"));
        Assert.Equal([@"X:\work\old\a.txt"], Find(@"old\"));
        Assert.Equal([@"X:\work\old\a.txt"], Find(@"rk\old\a"));
    }

    [Fact]
    public void PathQueryRestartsInsideRepeatedText()
    {
        var outer = Add("aa", isDirectory: true);
        var inner = Add("aab", outer, isDirectory: true);
        Add("x.txt", inner);

        Assert.Equal([@"X:\aa\aab\x.txt"], Find(@"A\AAB\x"));
    }

    [Fact]
    public void PathQueryFollowsARenamedFolder()
    {
        var folder = Add("old", isDirectory: true);
        Add("a.txt", folder);
        Assert.Equal([@"X:\old\a.txt"], Find(@"old\a"));

        _volume.Records.Upsert(folder, Root, "new", isDirectory: true);

        Assert.Empty(Find(@"old\a"));
        Assert.Equal([@"X:\new\a.txt"], Find(@"new\a"));
    }

    [Fact]
    public void LongerExecutableStillOutranksShortFiles()
    {
        for (var index = 0; index < 100; index++)
        {
            Add($"tool{index}");
        }

        Add("tool-with-a-long-name.exe");

        Assert.Equal(@"X:\tool-with-a-long-name.exe", Find("tool", limit: 3)[0]);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("te")]
    [InlineData("temp")]
    [InlineData("te a")]
    [InlineData("data tea")]
    [InlineData("unins")]
    [InlineData(@"s\")]
    [InlineData(@"windows\win")]
    [InlineData(@"X:\te")]
    public void PruningKeepsTheSameResultsAsRankingEverything(string query)
    {
        const int Limit = 5;
        string[] folderNames = ["Windows", "WinSxS", "Recent", "Temp", "node_modules", "data", "apps"];
        string[] fileNames = ["a", "tea", "temp", "uninstall", "unins000", "windows", "data", "my_tea", "tea.data", "data - tea"];
        string[] extensions = ["", ".txt", ".exe", ".lnk"];
        var random = new Random(7);
        var folders = new List<(ulong Id, int Depth)> { (Root, 0) };
        var entries = new List<ulong>();
        for (var index = 0; index < 3000; index++)
        {
            var (parent, depth) = folders[random.Next(folders.Count)];
            if (index % 6 == 0)
            {
                var folder = Add(folderNames[random.Next(folderNames.Length)], parent, isDirectory: true);
                entries.Add(folder);
                if (depth < 6)
                {
                    folders.Add((folder, depth + 1));
                }
            }
            else
            {
                var name = fileNames[random.Next(fileNames.Length)] + extensions[random.Next(extensions.Length)];
                entries.Add(Add(name, parent));
            }
        }

        var categories = new CategoryCatalog(new FileTypeOptions());
        var noise = new NoiseFilter(new NoiseOptions());
        var expected = new TopN<SearchResult>(Limit, SortKey.CreateDefault());
        foreach (var id in entries)
        {
            Assert.True(_volume.Records.TryGet(id, out var record, out var span));
            var name = span.ToString();
            var path = PathResolver.Resolve(_volume.Records, @"X:\", record.ParentId, name);
            var match = Matcher.Match(name, path, query, allowSubsequence: false);
            if (match != MatchKind.None)
            {
                var category = noise.RankAs(categories.Classify(name, record.IsDirectory), path);
                var item = new SearchItem(path, name, category, path);
                expected.Add(new SearchResult(item, match, noise.IsNoisy(item), 0));
            }
        }

        Assert.Equal(expected.ToSortedList().Select(result => result.Item.Path), Find(query, Limit));
    }

    [Fact]
    public void RemovedEntriesAreNotFound()
    {
        var id = Add("gone.txt");
        _volume.Records.Remove(id);

        Assert.Empty(Find("gone"));
    }
}
