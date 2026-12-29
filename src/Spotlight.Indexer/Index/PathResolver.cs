namespace Spotlight.Indexer.Index;

/// <summary>Builds a path from the parent chain only when one is asked for.</summary>
public static class PathResolver
{
    // Deeper than any real tree; stops a chain that loops while entries are moving.
    private const int MaximumDepth = 512;
    private const char Separator = '\\';

    /// <param name="root">The volume root, which stands for any unknown parent.</param>
    public static string Resolve(RecordStore store, string root, ulong parentId, ReadOnlySpan<char> name)
    {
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
