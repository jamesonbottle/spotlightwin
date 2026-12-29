using Spotlight.Indexer.Ntfs;
using Windows.Win32;

namespace Spotlight.Indexer.Index;

/// <summary>The index of one volume. One thread changes it; any number search it.</summary>
public sealed class VolumeIndex(VolumeInfo volume)
{
    private volatile RecordStore _records = new();

    public VolumeInfo Volume { get; } = volume;

    public RecordStore Records => _records;

    public string PathOf(ulong parentId, ReadOnlySpan<char> name) =>
        PathResolver.Resolve(Records, Volume.Root, parentId, name);

    /// <summary>Fills the index from the master file table.</summary>
    public void Scan(VolumeHandle handle, CancellationToken cancellationToken)
    {
        // A first scan is searchable as it fills; a rescan replaces the old entries only when complete.
        var records = new RecordStore();
        var first = _records.Count == 0;
        if (first)
        {
            _records = records;
        }

        MftEnumerator.Enumerate(
            handle,
            (in UsnEntry entry, ReadOnlySpan<char> name) =>
                records.Upsert(entry.Id, entry.ParentId, name, entry.IsDirectory),
            cancellationToken);
        _records = records;

        // Growing left the smaller arrays behind; give that memory back before idling.
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }

    /// <summary>Replaces the entries with ones loaded from disk.</summary>
    public void Restore(RecordStore records) => _records = records;

    /// <summary>Applies one change journal record.</summary>
    public void Apply(in UsnEntry entry, ReadOnlySpan<char> name)
    {
        if ((entry.Reason & PInvoke.USN_REASON_FILE_DELETE) != 0)
        {
            _records.Remove(entry.Id);
        }
        else if ((entry.Reason & PInvoke.USN_REASON_RENAME_OLD_NAME) == 0
            || (entry.Reason & PInvoke.USN_REASON_RENAME_NEW_NAME) != 0)
        {
            // A record with only the old name is followed by one with the new.
            _records.Upsert(entry.Id, entry.ParentId, name, entry.IsDirectory);
        }
    }
}
