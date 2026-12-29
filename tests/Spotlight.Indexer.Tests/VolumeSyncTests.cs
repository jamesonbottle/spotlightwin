using Spotlight.Indexer.Index;
using Spotlight.Indexer.Ntfs;
using Xunit;

namespace Spotlight.Indexer.Tests;

/// <summary>Follows a real volume, so it needs an elevated terminal.</summary>
public sealed class VolumeSyncTests
{
    private static bool Has(VolumeIndex index, string name)
    {
        var records = index.Records.Read();
        for (var slot = 0; slot < records.Count; slot++)
        {
            if (!records[slot].IsRemoved && records.NameOf(records[slot]).SequenceEqual(name))
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public void ChangesAppearAndSurviveRestart()
    {
        Assert.SkipUnless(Environment.IsPrivilegedProcess, "Needs an elevated terminal.");
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("spotlight-sync-");
        var saved = Path.Combine(folder.FullName, "snapshots");
        try
        {
            var volume = Volumes.FindFixed().Single(
                found => folder.FullName.StartsWith(found.Root, StringComparison.OrdinalIgnoreCase));
            var created = $"{Guid.NewGuid():N}.txt";
            var renamed = $"{Guid.NewGuid():N}.txt";
            var later = $"{Guid.NewGuid():N}.txt";

            using (var sync = new VolumeSync(new VolumeIndex(volume), new SnapshotStore(saved)))
            {
                Assert.False(sync.Start(token));

                File.WriteAllText(Path.Combine(folder.FullName, created), string.Empty);
                sync.CatchUp(token);
                Assert.True(Has(sync.Index, created));

                File.Move(Path.Combine(folder.FullName, created), Path.Combine(folder.FullName, renamed));
                sync.CatchUp(token);
                Assert.False(Has(sync.Index, created));
                Assert.True(Has(sync.Index, renamed));
                sync.Save();
            }

            // Changed while nothing was watching.
            File.WriteAllText(Path.Combine(folder.FullName, later), string.Empty);
            using (var sync = new VolumeSync(new VolumeIndex(volume), new SnapshotStore(saved)))
            {
                Assert.True(sync.Start(token));
                Assert.True(Has(sync.Index, renamed));
                Assert.True(Has(sync.Index, later));

                File.Delete(Path.Combine(folder.FullName, later));
                sync.CatchUp(token);
                Assert.False(Has(sync.Index, later));
            }

            // A position from another journal means the changes since then are unknown.
            var store = new SnapshotStore(saved);
            Assert.True(store.Save(new SnapshotHeader(volume.Serial, 1, 0), new RecordStore()));
            using (var sync = new VolumeSync(new VolumeIndex(volume), store))
            {
                Assert.False(sync.Start(token));
                Assert.True(Has(sync.Index, renamed));
            }
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
