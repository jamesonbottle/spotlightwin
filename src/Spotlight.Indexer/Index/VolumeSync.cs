using Spotlight.Indexer.Ntfs;

namespace Spotlight.Indexer.Index;

/// <summary>Keeps one volume's index equal to the volume. Used by one thread at a time.</summary>
public sealed class VolumeSync(VolumeIndex index, SnapshotStore snapshots) : IDisposable
{
    private VolumeHandle? _handle;
    private ulong _journalId;
    private long _position;
    private long _saved = -1;

    public VolumeIndex Index => index;

    /// <summary>Filling left outgrown arrays behind; gives that memory back before idling.</summary>
    private static void Trim() =>
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);

    /// <summary>Loads the saved entries and replays the journal, or scans.</summary>
    /// <returns>Whether the saved entries were used.</returns>
    public bool Start(CancellationToken cancellationToken)
    {
        _handle = VolumeHandle.Open(index.Volume.Root);
        if (snapshots.Load(index.Volume.Serial) is var (header, records))
        {
            index.Restore(records);
            _journalId = header.JournalId;
            _position = header.NextUsn;
            _saved = header.NextUsn;
            if (TryReplay(cancellationToken))
            {
                Trim();
                return true;
            }
        }

        Rescan(cancellationToken);
        return false;
    }

    public void CatchUp(CancellationToken cancellationToken)
    {
        if (!TryReplay(cancellationToken))
        {
            Rescan(cancellationToken);
        }
    }

    /// <summary>Saves when the journal has moved since the last save.</summary>
    public void Save()
    {
        if (_handle is not null && _position != _saved
            && snapshots.Save(new SnapshotHeader(index.Volume.Serial, _journalId, _position), index.Records))
        {
            _saved = _position;
        }
    }

    public void Dispose() => _handle?.Dispose();

    private bool TryReplay(CancellationToken cancellationToken) =>
        JournalReader.TryRead(_handle!, _journalId, ref _position, index.Apply, cancellationToken);

    private void Rescan(CancellationToken cancellationToken)
    {
        // Taken before the scan, so nothing that changes during it is missed.
        var state = _handle!.QueryJournal();
        index.Scan(_handle, cancellationToken);
        _journalId = state.JournalId;
        _position = state.NextUsn;
        _saved = -1;
        Trim();
    }
}
