using System.Collections.Concurrent;
using Spotlight.Core.Matching;

namespace Spotlight.Indexer.Index;

/// <summary>
/// The entries of one volume. One writer and any number of readers, none of whom
/// wait: a change appends a new record and marks the old one removed.
/// </summary>
public sealed class RecordStore
{
    private const int InitialCapacity = 16 * 1024;

    private readonly ConcurrentDictionary<ulong, int> _slots = new();
    private readonly NameBuffer _names = new();
    private FileRecord[] _records = new FileRecord[InitialCapacity];
    private int _count;

    /// <summary>Live entries.</summary>
    public int Count => _slots.Count;

    public void Upsert(ulong id, ulong parentId, ReadOnlySpan<char> name, bool isDirectory)
    {
        var traits = isDirectory ? EntryTraits.Directory : EntryTraits.None;
        var known = _slots.TryGetValue(id, out var old);

        // Most journal records report a data change, which leaves the name as it is.
        if (known
            && _records[old].ParentId == parentId
            && _records[old].Traits == traits
            && name.SequenceEqual(_names.Chars.AsSpan(_records[old].NameOffset, _records[old].NameLength)))
        {
            return;
        }

        var records = _records;
        var slot = _count;
        if (slot == records.Length)
        {
            var grown = new FileRecord[checked(records.Length + (records.Length / 2))];
            records.AsSpan().CopyTo(grown);
            records = grown;
            Volatile.Write(ref _records, grown);
        }

        records[slot] = new FileRecord
        {
            Id = id,
            ParentId = parentId,
            NameOffset = _names.Append(name),
            NameLength = (ushort)name.Length,
            Characters = CharacterMask.Of(name),
            Traits = traits,
        };
        Volatile.Write(ref _count, slot + 1);
        _slots[id] = slot;
        if (known)
        {
            records[old].Traits |= EntryTraits.Removed;
        }
    }

    public void Remove(ulong id)
    {
        if (_slots.TryRemove(id, out var slot))
        {
            _records[slot].Traits |= EntryTraits.Removed;
        }
    }

    /// <summary>The entries as of now; some may be marked removed.</summary>
    public Snapshot Read()
    {
        var count = Volatile.Read(ref _count);
        return new Snapshot(Volatile.Read(ref _records), count, _names.Chars);
    }

    public bool TryGet(ulong id, out FileRecord record, out ReadOnlySpan<char> name)
    {
        if (_slots.TryGetValue(id, out var slot))
        {
            record = Volatile.Read(ref _records)[slot];
            name = _names.Chars.AsSpan(record.NameOffset, record.NameLength);
            return true;
        }

        record = default;
        name = default;
        return false;
    }

    public readonly struct Snapshot(FileRecord[] records, int count, char[] names)
    {
        public int Count => count;

        public ref readonly FileRecord this[int index] => ref records[index];

        public ReadOnlySpan<char> NameOf(in FileRecord record) => names.AsSpan(record.NameOffset, record.NameLength);
    }
}
