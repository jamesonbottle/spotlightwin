using Spotlight.Indexer.Ntfs;

namespace Spotlight.Indexer.Index;

/// <summary>The index of one volume.</summary>
public sealed class VolumeIndex(VolumeInfo volume)
{
    public VolumeInfo Volume { get; } = volume;

    public RecordStore Records { get; private set; } = new();

    public string PathOf(ulong parentId, ReadOnlySpan<char> name) =>
        PathResolver.Resolve(Records, Volume.Root, parentId, name);

    /// <summary>Fills the index from the master file table.</summary>
    public void Scan(VolumeHandle handle, CancellationToken cancellationToken)
    {
        var records = new RecordStore();
        Records = records;
        MftEnumerator.Enumerate(
            handle,
            (in UsnEntry entry, ReadOnlySpan<char> name) =>
                records.Upsert(entry.Id, entry.ParentId, name, entry.IsDirectory),
            cancellationToken);

        // Growing left the smaller arrays behind; give that memory back before idling.
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }
}
