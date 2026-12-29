using BenchmarkDotNet.Attributes;
using Spotlight.Core;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Spotlight.Indexer.Index;
using Spotlight.Indexer.Ntfs;

namespace Spotlight.Benchmarks;

/// <summary>One keystroke against a synthetic volume of a million entries.</summary>
[MemoryDiagnoser]
public class SearchBenchmarks
{
    private const int Entries = 1_000_000;
    private const int FilesPerFolder = 20;
    private const ulong Root = 5;

    private static readonly string[] Words =
        ["report", "setup", "readme", "photo", "index", "config", "data", "notes", "cache", "module"];

    private readonly VolumeIndex _volume = new(new VolumeInfo(@"X:\", 1, IsNtfs: true));
    private IndexSearch _search = null!;
    private int _limit;

    [Params("e", "con", "readme", "zzqqxx", @"data\no")]
    public string Query { get; set; } = string.Empty;

    [GlobalSetup]
    public void Setup()
    {
        var fileTypes = new FileTypeOptions();
        _search = new IndexSearch(
            new CategoryCatalog(fileTypes), new NoiseFilter(new NoiseOptions(), fileTypes), SortKey.CreateDefault());
        _limit = new SearchOptions().FileCandidates;

        var random = new Random(1);
        var folder = Root;
        for (ulong id = 100; id < 100 + Entries; id++)
        {
            var word = Words[random.Next(Words.Length)];
            var isFolder = id % FilesPerFolder == 0;
            var name = isFolder ? $"{word}-{id}" : $"{word} {Words[random.Next(Words.Length)]} {id}.txt";
            _volume.Records.Upsert(id, isFolder ? Root : folder, name, isFolder);
            if (isFolder)
            {
                folder = id;
            }
        }
    }

    [Benchmark]
    public IReadOnlyList<SearchResult> Keystroke() =>
        _search.Search([_volume], Query, _limit, CancellationToken.None);
}
