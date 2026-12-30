using Spotlight.Indexer.Index;
using Xunit;

namespace Spotlight.Indexer.Tests;

public sealed class DataRemovalTests
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"spotlight-{Guid.NewGuid():N}");

    // Integration: only an elevated process can own the folder.
    [Fact]
    public void SnapshotsAndFolderAreRemoved()
    {
        Assert.True(new SnapshotStore(_folder).Save(new SnapshotHeader(7, 42, 1234), new RecordStore()));

        Assert.Equal(0, DataRemoval.Run(_folder));

        Assert.False(Directory.Exists(_folder));
    }

    [Fact]
    public void MissingFolderIsNotCreated()
    {
        Assert.Equal(0, DataRemoval.Run(_folder));

        Assert.False(Directory.Exists(_folder));
    }
}
