using Spotlight.Indexer.Index;
using Xunit;

namespace Spotlight.Indexer.Tests;

public sealed class SnapshotTests
{
    private static readonly SnapshotHeader Header = new(7, 42, 1234);

    private static byte[] Saved()
    {
        var store = new RecordStore();
        store.Upsert(10, 5, "folder", isDirectory: true);
        store.Upsert(20, 10, "naïve 😀.txt", isDirectory: false);
        store.Upsert(30, 5, "gone", isDirectory: false);
        store.Remove(30);
        using var stream = new MemoryStream();
        Snapshot.Write(stream, Header, store);
        return stream.ToArray();
    }

    [Fact]
    public void LiveEntriesAndPositionSurvive()
    {
        var loaded = Snapshot.Read(new MemoryStream(Saved()));

        Assert.NotNull(loaded);
        var (header, records) = loaded.Value;
        Assert.Equal(Header, header);
        Assert.Equal(2, records.Count);
        Assert.True(records.TryGet(20, out var record, out var name));
        Assert.Equal("naïve 😀.txt", name.ToString());
        Assert.Equal(10UL, record.ParentId);
    }

    [Fact]
    public void CutShortFileIsRejected()
    {
        var bytes = Saved();

        Assert.Null(Snapshot.Read(new MemoryStream(bytes[..^3])));
    }

    [Fact]
    public void ForeignFileIsRejected() =>
        Assert.Null(Snapshot.Read(new MemoryStream([1, 2, 3, 4, 5, 6, 7, 8])));
}
