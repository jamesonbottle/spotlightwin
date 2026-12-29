using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Spotlight.Indexer.Index;
using Spotlight.Indexer.Ntfs;

namespace Spotlight.Indexer;

/// <summary>Scans every volume and prints how long it took; a check, not a server.</summary>
public static class ScanReport
{
    public static int Run(TextWriter output, CancellationToken cancellationToken)
    {
        var failures = 0;
        var indexes = new List<VolumeIndex>();
        foreach (var volume in Volumes.FindFixed().Where(found => found.IsNtfs))
        {
            try
            {
                var watch = Stopwatch.StartNew();
                var index = new VolumeIndex(volume);
                using var handle = VolumeHandle.Open(volume.Root);
                index.Scan(handle, cancellationToken);
                indexes.Add(index);
                output.WriteLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{volume.Root} {index.Records.Count} entries in {watch.Elapsed.TotalSeconds:F1} s"));
            }
            catch (Win32Exception exception)
            {
                failures++;
                output.WriteLine($"{volume.Root} failed: {exception.Message}");
            }
        }

        using var process = Process.GetCurrentProcess();
        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture, $"Private memory {process.PrivateMemorySize64 / (1024 * 1024)} MB"));

        // The memory figure is only true while the indexes are still alive.
        GC.KeepAlive(indexes);
        return failures == 0 ? 0 : 1;
    }
}
