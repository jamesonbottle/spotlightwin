using System.Runtime.InteropServices;
using System.Text;

namespace Spotlight.Indexer.Index;

/// <summary>Which volume and journal position saved entries belong to.</summary>
public readonly record struct SnapshotHeader(uint Serial, ulong JournalId, long NextUsn);

/// <summary>The saved form of one volume's entries: a versioned header, then live records.</summary>
public static class Snapshot
{
    private const uint Magic = 0x58495053;
    private const int Version = 1;

    /// <summary>Call from the thread that changes the store.</summary>
    public static void Write(Stream stream, in SnapshotHeader header, RecordStore store)
    {
        ArgumentNullException.ThrowIfNull(store);

        using var writer = new BinaryWriter(stream, Encoding.Unicode, leaveOpen: true);
        var records = store.Read();
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(header.Serial);
        writer.Write(header.JournalId);
        writer.Write(header.NextUsn);
        writer.Write(store.Count);
        for (var slot = 0; slot < records.Count; slot++)
        {
            ref readonly var record = ref records[slot];
            if (record.IsRemoved)
            {
                continue;
            }

            writer.Write(record.Id);
            writer.Write(record.ParentId);
            writer.Write(record.IsDirectory);
            writer.Write(record.NameLength);
            writer.Write(MemoryMarshal.AsBytes(records.NameOf(record)));
        }

        // A file cut short lacks this.
        writer.Write(Magic);
    }

    /// <returns>Null when the data is damaged or of another version.</returns>
    public static (SnapshotHeader Header, RecordStore Records)? Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.Unicode, leaveOpen: true);
        try
        {
            if (reader.ReadUInt32() != Magic || reader.ReadInt32() != Version)
            {
                return null;
            }

            var header = new SnapshotHeader(reader.ReadUInt32(), reader.ReadUInt64(), reader.ReadInt64());
            var count = reader.ReadInt32();
            var store = new RecordStore();
            var name = new char[ushort.MaxValue];
            for (var index = 0; index < count; index++)
            {
                var id = reader.ReadUInt64();
                var parentId = reader.ReadUInt64();
                var isDirectory = reader.ReadBoolean();
                var length = reader.ReadUInt16();
                reader.BaseStream.ReadExactly(MemoryMarshal.AsBytes(name.AsSpan(0, length)));
                store.Upsert(id, parentId, name.AsSpan(0, length), isDirectory);
            }

            return reader.ReadUInt32() == Magic ? (header, store) : null;
        }
        catch (EndOfStreamException)
        {
            return null;
        }
    }
}
