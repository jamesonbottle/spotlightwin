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
            var scope = new Scope(
                root,
                store,
                query,
                folders,
                new FolderTraits(store, records.Count, root, noise),
                // A path holds the query at its very start only if the query starts at the root.
                !separated
                    || root.StartsWith(query, StringComparison.OrdinalIgnoreCase)
                    || query.StartsWith(root, StringComparison.OrdinalIgnoreCase));

            // When no folder holds the whole query, only names starting with its last part can.
            var tail = separated ? query[(query.LastIndexOf(PathSeparator) + 1)..] : query;
            var namesOnly = folders is null || !AnyFolderHolds(folders, store, records, options);
            var required = namesOnly ? CharacterMask.Of(tail) : 0;
            var starting = folders is not null && namesOnly ? tail : string.Empty;

            Parallel.ForEach(
                Partitioner.Create(0, records.Count),
                options,
                () => new Worker(new TopN<SearchResult>(limit, order)),
                (range, _, worker) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    for (var slot = range.Item1; slot < range.Item2; slot++)
                    {
                        ref readonly var record = ref records[slot];
                        if (CharacterMask.Covers(record.Characters, required)
                            && !record.IsRemoved
                            && record.Id != record.ParentId
                            && (starting.Length == 0
                                || records.NameOf(record).StartsWith(starting, StringComparison.OrdinalIgnoreCase)))
                        {
                            Consider(scope, records, slot, worker);
                        }
                    }

                    return worker;
                },
                worker =>
                {
                    lock (best)
                    {
                        foreach (var result in worker.Top.ToSortedList())
                        {
                            best.Add(result);
                        }
                    }
                });
        }

        return best.ToSortedList();
    }

    private static bool AnyFolderHolds(
        FolderQuery folders, RecordStore store, RecordStore.Snapshot records, ParallelOptions options)
    {
        var found = false;
        Parallel.ForEach(
            Partitioner.Create(0, records.Count),
            options,
            (range, loop) =>
            {
                options.CancellationToken.ThrowIfCancellationRequested();
                for (var slot = range.Item1; slot < range.Item2 && !loop.IsStopped; slot++)
                {
                    ref readonly var record = ref records[slot];
                    if (record.IsDirectory && !record.IsRemoved && folders.Holds(store.ParentSlot(slot), slot))
                    {
                        Volatile.Write(ref found, true);
                        loop.Stop();
                    }
                }
            });
        return found;
    }

    private void Consider(in Scope scope, RecordStore.Snapshot records, int slot, Worker worker)
    {
        ref readonly var record = ref records[slot];
        var name = records.NameOf(record);
        var query = scope.Query;
        var top = worker.Top;

        // The best this entry could do on length alone. Once the list is full of good matches,
        // that rules out most names without reading a character of them.
        var full = top.TryPeekWorst(out var worst);
        var longest = scope.Folders is null ? name.Length : int.MaxValue;
        var hopeful = !scope.StartsAtRoot || longest < query.Length ? MatchKind.WordStart
            : longest == query.Length ? MatchKind.Exact
            : MatchKind.Prefix;

        // An executable or a folder may outrank a file however well the file matches.
        if (full
            && worst.Item.Category <= Category.LooseExecutable
            && !SortKey.CouldOutrank(Category.LooseExecutable, false, hopeful, name.Length, 0, worst))
        {
            return;
        }

        var category = categories.Classify(name, record.IsDirectory);
        if (full && !SortKey.CouldOutrank(category, false, hopeful, name.Length, 0, worst))
        {
            return;
        }

        var match = MatchKind.None;
        if (scope.Folders is null)
        {
            // Where only a prefix would still do, there is no need to search the whole name.
            if (full && !SortKey.CouldOutrank(category, false, MatchKind.WordStart, name.Length, 0, worst))
            {
                if (!name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                match = name.Length == query.Length ? MatchKind.Exact : MatchKind.Prefix;
            }
            else
            {
                match = Matcher.Match(name, query, allowSubsequence: false);
            }

            if (match == MatchKind.None
                || (full && !SortKey.CouldOutrank(category, false, match, name.Length, 0, worst)))
            {
                return;
            }
        }
        else if (!scope.Folders.Matches(slot, name))
        {
            return;
        }

        // Where the entry lies settles its category, noise flag and depth, all without its path.
        var parent = scope.Store.ParentSlot(slot);
        var trait = scope.Traits.Of(parent);
        if (category == Category.LooseExecutable
            && (trait.HoldsDocumentShortcuts || scope.Traits.EndsRun(noise.DocumentShortcutRuns, name, parent)))
        {
            category = Category.File;
        }

        var noisy = trait.IsNoisy
            || scope.Traits.EndsRun(noise.NoiseRuns, name, parent)
            || noise.IsUninstaller(name, category);
        var bound = scope.Folders is null ? match : hopeful;
        if (full && !SortKey.CouldOutrank(category, noisy, bound, name.Length, trait.Depth, worst))
        {
            return;
        }

        var path = PathResolver.Write(scope.Store, scope.Root, parent, name, ref worker.Path);
        if (scope.Folders is not null)
        {
            match = Matcher.Match(path, query, allowSubsequence: false);
        }

        // Only now can a tie on everything else be settled, still without keeping the path.
        if (match == MatchKind.None
            || (full && !SortKey.CouldOutrank(category, noisy, match, name.Length, trait.Depth, worst, path)))
        {
            return;
        }

        var text = path.ToString();
        var item = new SearchItem(text, name.ToString(), category, text);
        top.Add(new SearchResult(item, match, noisy, 0));
    }

    /// <summary>What one query needs from one volume.</summary>
    private readonly record struct Scope(
        string Root,
        RecordStore Store,
        string Query,
        FolderQuery? Folders,
        FolderTraits Traits,
        bool StartsAtRoot);

    /// <summary>What one thread keeps between entries.</summary>
    private sealed class Worker(TopN<SearchResult> top)
    {
        // Longer than most paths; grows for the rest.
        public char[] Path = new char[260];

        public TopN<SearchResult> Top => top;
    }
}
