using Spotlight.Indexer.Index;
using Spotlight.Indexer.Ntfs;
using Xunit;

namespace Spotlight.Indexer.Tests;

/// <summary>Reads a real volume, so it needs an elevated terminal.</summary>
public sealed class VolumeScanTests
{
    [Fact]
    public void ScanFindsKnownFile()
    {
        Assert.SkipUnless(Environment.IsPrivilegedProcess, "Needs an elevated terminal.");
        var folder = Directory.CreateTempSubdirectory("spotlight-scan-");
        try
        {
            var name = $"{Guid.NewGuid():N}.txt";
            var path = Path.Combine(folder.FullName, name);
            File.WriteAllText(path, string.Empty);
            var volume = Volumes.FindFixed().Single(
                found => path.StartsWith(found.Root, StringComparison.OrdinalIgnoreCase));
            var index = new VolumeIndex(volume);

            using var handle = VolumeHandle.Open(volume.Root);
            index.Scan(handle, TestContext.Current.CancellationToken);

            var records = index.Records.Read();
            var paths = new List<string>();
            for (var slot = 0; slot < records.Count; slot++)
            {
                if (records.NameOf(records[slot]).SequenceEqual(name))
                {
                    paths.Add(index.PathOf(records[slot].ParentId, name));
                }
            }

            // The temp folder may be given in its short 8.3 form, so compare the tail.
            var found = Assert.Single(paths);
            Assert.EndsWith($@"\{folder.Name}\{name}", found, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
