namespace Spotlight.Indexer.Index;

/// <summary>Builds a path from the parent chain only when one is asked for.</summary>
public static class PathResolver
{
    // Deeper than any real tree; stops a chain that loops while entries are moving.
    private const int MaximumDepth = 512;
    private const char Separator = '\\';

    /// <summary>
    /// Writes the path of an entry into <paramref name="buffer"/>, growing it when needed, so
    /// that a path which is only looked at costs no allocation.
    /// </summary>
    /// <param name="parent">Slot of the folder holding the entry, or -1 for the volume root.</param>
    public static ReadOnlySpan<char> Write(
        RecordStore store, string root, int parent, ReadOnlySpan<char> name, ref char[] buffer)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(buffer);

        Span<int> chain = stackalloc int[MaximumDepth];
        var depth = 0;
        var length = root.Length + name.Length;
        while (depth < MaximumDepth && parent >= 0 && !store.IsRoot(parent))
        {
            chain[depth++] = parent;
            length += store.NameAt(parent).Length + 1;
            parent = store.ParentSlot(parent);
        }

        if (length > buffer.Length)
        {
            buffer = new char[Math.Max(length, buffer.Length * 2)];
        }

        root.CopyTo(buffer);
        var end = root.Length;
        while (depth > 0)
        {
            var folder = store.NameAt(chain[--depth]);
            folder.CopyTo(buffer.AsSpan(end));
            end += folder.Length;
            buffer[end++] = Separator;
        }

        name.CopyTo(buffer.AsSpan(end));
        return buffer.AsSpan(0, length);
    }

    /// <param name="root">The volume root, which stands for any unknown parent.</param>
    public static string Resolve(RecordStore store, string root, ulong parentId, ReadOnlySpan<char> name)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(root);

        var parents = new List<ulong>();
        var length = root.Length + name.Length;
        var id = parentId;
        while (parents.Count < MaximumDepth
            && store.TryGet(id, out var record, out var parentName)
            && record.ParentId != id)
        {
            parents.Add(id);
            length += parentName.Length + 1;
            id = record.ParentId;
        }

        var buffer = new char[length];
        var end = length - name.Length;
        name.CopyTo(buffer.AsSpan(end));
        foreach (var parent in parents)
        {
            // An entry renamed since the first pass keeps the room it had then.
            if (!store.TryGet(parent, out _, out var parentName) || parentName.Length + 1 > end - root.Length)
            {
                break;
            }

            buffer[--end] = Separator;
            end -= parentName.Length;
            parentName.CopyTo(buffer.AsSpan(end));
        }

        root.CopyTo(buffer);
        return end == root.Length
            ? new string(buffer)
            : string.Concat(root, buffer.AsSpan(end));
    }
}
