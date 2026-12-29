using System.Collections.Concurrent;
using Spotlight.Core;
using Spotlight.Core.Matching;
using Spotlight.Core.Models;
using Spotlight.Core.Ranking;

namespace Spotlight.Indexer.Index;

/// <summary>Finds the best files and folders across volumes, on all cores.</summary>
public sealed class IndexSearch(CategoryCatalog categories, NoiseFilter noise, IComparer<SearchResult> order)
{
    private const char PathSeparator = '\\';

    public IReadOnlyList<SearchResult> Search(
        IEnumerable<VolumeIndex> volumes, string query, int limit, CancellationToken cancellationToken)
    {
        var best = new TopN<SearchResult>(limit, order);
        if (query.Length == 0 || limit <= 0)
        {
            return best.ToSortedList();
        }

        // A path query may match in the folders, so names cannot be skipped for it.
        var separated = query.Contains(PathSeparator, StringComparison.Ordinal);
        var required = separated ? 0 : CharacterMask.Of(query);
        var options = new ParallelOptions { CancellationToken = cancellationToken };
        foreach (var volume in volumes)
        {
            var store = volume.Records;
            var records = store.Read();
            if (records.Count == 0)
            {
                continue;
            }

            var root = volume.Volume.Root;
            var folders = separated ? new FolderQuery(store, records.Count, root, query) : null;

            // A path holds the query at its very start only if the query starts at the root.
            var startsAtRoot = !separated
                || root.StartsWith(query, StringComparison.OrdinalIgnoreCase)
                || query.StartsWith(root, StringComparison.OrdinalIgnoreCase);
            Parallel.ForEach(
                Partitioner.Create(0, records.Count),
                options,
                () => new TopN<SearchResult>(limit, order),
                (range, _, top) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    for (var slot = range.Item1; slot < range.Item2; slot++)
                    {
                        ref readonly var record = ref records[slot];
                        if (CharacterMask.Covers(record.Characters, required)
                            && !record.IsRemoved
                            && record.Id != record.ParentId)
                        {
                            Consider(root, store, records, slot, query, folders, startsAtRoot, top);
                        }
                    }

                    return top;
                },
                top =>
                {
                    lock (best)
                    {
                        foreach (var result in top.ToSortedList())
                        {
                            best.Add(result);
                        }
                    }
                });
        }

        return best.ToSortedList();
    }

    private void Consider(
        string root,
        RecordStore store,
        RecordStore.Snapshot records,
        int slot,
        string query,
        FolderQuery? folders,
        bool startsAtRoot,
        TopN<SearchResult> top)
    {
        ref readonly var record = ref records[slot];
        var name = records.NameOf(record);

        // The best this entry could do on length alone. Once the list is full of good matches,
        // that rules out most names without reading a character of them.
        var full = top.TryPeekWorst(out var worst);
        var longest = folders is null ? name.Length : int.MaxValue;
        var hopeful = !startsAtRoot || longest < query.Length ? MatchKind.WordStart
            : longest == query.Length ? MatchKind.Exact
            : MatchKind.Prefix;

        // An executable or a folder may outrank a file however well the file matches.
        if (full
            && worst.Item.Category <= Category.LooseExecutable
            && !SortKey.CouldOutrank(Category.LooseExecutable, hopeful, name.Length, worst))
        {
            return;
        }

        var category = categories.Classify(name, record.IsDirectory);
        if (full && !SortKey.CouldOutrank(category, hopeful, name.Length, worst))
        {
            return;
        }

        string? path = null;
        MatchKind match;
        if (folders is null)
        {
            match = Matcher.Match(name, query, allowSubsequence: false);
        }
        else if (folders.Matches(slot, name))
        {
            path = PathResolver.Resolve(store, root, record.ParentId, name);
            match = Matcher.Match(path, query, allowSubsequence: false);
        }
        else
        {
            return;
        }

        if (match == MatchKind.None || (full && !SortKey.CouldOutrank(category, match, name.Length, worst)))
        {
            return;
        }

        path ??= PathResolver.Resolve(store, root, record.ParentId, name);
        var item = new SearchItem(path, name.ToString(), noise.RankAs(category, path), path);
        top.Add(new SearchResult(item, match, noise.IsNoisy(item), 0));
    }
}
