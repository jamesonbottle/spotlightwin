using Spotlight.Core.Ranking;

namespace Spotlight.Indexer.Index;

/// <summary>What a folder gives everything inside it, as far as ranking goes.</summary>
/// <param name="Depth">Separators in the path of an entry directly inside the folder.</param>
/// <param name="IsNoisy">The folder lies on a noise path.</param>
/// <param name="HoldsDocumentShortcuts">The folder lies where shortcuts point at documents.</param>
internal readonly record struct FolderTrait(int Depth, bool IsNoisy, bool HoldsDocumentShortcuts);

/// <summary>
/// Answers those questions for one query against one volume without building paths.
/// Each folder continues from its parent's answer and is worked out once.
/// </summary>
internal sealed class FolderTraits
{
    private const int NoisyBit = 1;
    private const int DocumentsBit = 2;
    private const int DepthShift = 2;

    // Deeper than any real tree; stops a chain that loops while entries are moving.
    private const int MaximumDepth = 512;

    private readonly RecordStore _store;
    private readonly NoiseFilter _noise;
    private readonly int _rootDepth;
    private readonly int _slots;

    /// <summary>Packed trait plus one by slot, so that zero means not yet read. Racing writers agree.</summary>
    private int[]? _known;

    public FolderTraits(RecordStore store, int slots, string root, NoiseFilter noise)
    {
        _store = store;
        _noise = noise;
        _rootDepth = root.AsSpan().Count('\\');
        _slots = slots;
    }

    /// <summary>The trait of the folder in <paramref name="folder"/>; -1 is the volume root.</summary>
    public FolderTrait Of(int folder)
    {
        // Made on first use: a query that matches nothing needs none.
        var known = LazyInitializer.EnsureInitialized(ref _known, () => new int[_slots]);
        Span<int> chain = stackalloc int[MaximumDepth];
        var depth = 0;
        var packed = _rootDepth << DepthShift;
        while (depth < MaximumDepth && folder >= 0 && !_store.IsRoot(folder))
        {
            if (folder < known.Length && known[folder] != 0)
            {
                packed = known[folder] - 1;
                break;
            }

            chain[depth++] = folder;
            folder = _store.ParentSlot(folder);
        }

        while (depth > 0)
        {
            folder = chain[--depth];
            var name = _store.NameAt(folder);
            var parent = _store.ParentSlot(folder);
            if ((packed & NoisyBit) == 0 && EndsRun(_noise.NoiseRuns, name, parent))
            {
                packed |= NoisyBit;
            }

            if ((packed & DocumentsBit) == 0 && EndsRun(_noise.DocumentShortcutRuns, name, parent))
            {
                packed |= DocumentsBit;
            }

            packed += 1 << DepthShift;
            if (folder < known.Length)
            {
                known[folder] = packed + 1;
            }
        }

        return new FolderTrait(packed >> DepthShift, (packed & NoisyBit) != 0, (packed & DocumentsBit) != 0);
    }

    /// <summary>
    /// Whether one of the runs of folder names ends at an entry called <paramref name="name"/>
    /// inside the folder in <paramref name="parent"/>.
    /// </summary>
    public bool EndsRun(IReadOnlyList<string[]> runs, ReadOnlySpan<char> name, int parent)
    {
        for (var at = 0; at < runs.Count; at++)
        {
            var run = runs[at];
            var index = run.Length - 1;
            if (!name.Equals(run[index], StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var folder = parent;
            while (index > 0
                && folder >= 0
                && !_store.IsRoot(folder)
                && _store.NameAt(folder).Equals(run[index - 1], StringComparison.OrdinalIgnoreCase))
            {
                index--;
                folder = _store.ParentSlot(folder);
            }

            if (index == 0)
            {
                return true;
            }
        }

        return false;
    }
}
