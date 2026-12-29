using Spotlight.Core;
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
        new NoiseFilter(new NoiseOptions(), new FileTypeOptions()),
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
    public void RemovedEntriesAreNotFound()
    {
        var id = Add("gone.txt");
        _volume.Records.Remove(id);

        Assert.Empty(Find("gone"));
    }
}
