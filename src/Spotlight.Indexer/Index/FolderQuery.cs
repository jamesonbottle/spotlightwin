namespace Spotlight.Indexer.Index;

/// <summary>
/// Answers, for one path query against one volume, whether a folder's path holds the
/// query and whether it ends with the query's folder part, without building the path.
/// Each folder continues from its parent's answer and is read once per query.
/// </summary>
internal sealed class FolderQuery
{
    private const char Separator = '\\';

    // Deeper than any real tree; stops a chain that loops while entries are moving.
    private const int MaximumDepth = 512;

    private readonly RecordStore _store;
    private readonly string _query;

    /// <summary>For each prefix of the query, the longest shorter prefix that also ends it.</summary>
    private readonly int[] _fallback;

    /// <summary>Length of the query up to and with its last separator.</summary>
    private readonly int _head;

    private readonly int _root;

    /// <summary>State plus one by slot, so that zero means not yet read. Racing writers agree.</summary>
    private readonly int[] _known;

    public FolderQuery(RecordStore store, int slots, string root, string query)
    {
        _store = store;
        _query = query;
        _head = query.LastIndexOf(Separator, StringComparison.Ordinal) + 1;
        _fallback = new int[query.Length];
        for (int index = 1, length = 0; index < query.Length; index++)
        {
            while (length > 0 && !Same(query[index], query[length]))
            {
                length = _fallback[length - 1];
            }

            if (Same(query[index], query[length]))
            {
                length++;
            }

            _fallback[index] = length;
        }

        _root = Feed(0, root);
        _known = new int[slots];
    }

    /// <summary>Whether the path of the entry in <paramref name="slot"/> holds the query.</summary>
    public bool Matches(int slot, ReadOnlySpan<char> name)
    {
        var state = StateOf(_store.ParentSlot(slot));
        if (state == _query.Length)
        {
            return true;
        }

        // Otherwise a match crosses into the name, which then starts with the query's last part.
        if (!name.StartsWith(_query.AsSpan(_head), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        while (state > _head)
        {
            state = _fallback[state - 1];
        }

        return state == _head;
    }

    /// <summary>Whether the path of the folder in <paramref name="slot"/>, separator included, holds the query.</summary>
    public bool Holds(int parent, int slot) =>
        StateOf(parent) == _query.Length || StateOf(slot) == _query.Length;

    /// <summary>How much of the query ends the folder's path and separator; all of it once found.</summary>
    private int StateOf(int folder)
    {
        Span<int> chain = stackalloc int[MaximumDepth];
        var depth = 0;
        var state = _root;
        while (depth < MaximumDepth && folder >= 0 && !_store.IsRoot(folder))
        {
            if (folder < _known.Length && _known[folder] != 0)
            {
                state = _known[folder] - 1;
                break;
            }

            chain[depth++] = folder;
            folder = _store.ParentSlot(folder);
        }

        while (depth > 0)
        {
            folder = chain[--depth];
            state = Feed(Feed(state, _store.NameAt(folder)), [Separator]);
            if (folder < _known.Length)
            {
                _known[folder] = state + 1;
            }
        }

        return state;
    }

    private int Feed(int state, ReadOnlySpan<char> text)
    {
        foreach (var character in text)
        {
            if (state == _query.Length)
            {
                break;
            }

            while (state > 0 && !Same(character, _query[state]))
            {
                state = _fallback[state - 1];
            }

            if (Same(character, _query[state]))
            {
                state++;
            }
        }

        return state;
    }

    private static bool Same(char x, char y) => x == y || char.ToUpperInvariant(x) == char.ToUpperInvariant(y);
}
