using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Spotlight.Core;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Spotlight.Indexer.Index;
using Spotlight.Indexer.Ntfs;

namespace Spotlight.Indexer;

/// <summary>Scans every volume and prints how long it took; a check, not a server.</summary>
public static class ScanReport
{
    private const int TimedRuns = 40;

    public static int Run(TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);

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

        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);

        // Measured before the timing runs leave their garbage behind.
        using var process = Process.GetCurrentProcess();
        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture, $"Private memory {process.PrivateMemorySize64 / (1024 * 1024)} MB"));

        TimeQueries(indexes, output, cancellationToken);

        // The memory figure is only true while the indexes are still alive.
        GC.KeepAlive(indexes);
        return failures == 0 ? 0 : 1;
    }

    /// <summary>Times common, rare and missing queries, as typed one key at a time.</summary>
    private static void TimeQueries(List<VolumeIndex> indexes, TextWriter output, CancellationToken cancellationToken)
    {
        var fileTypes = new FileTypeOptions();
        var search = new IndexSearch(
            new CategoryCatalog(fileTypes), new NoiseFilter(new NoiseOptions()), Spotlight.Core.Ranking.SortKey.CreateDefault());
        var limit = new SearchOptions().FileCandidates;
        foreach (var query in (string[])["e", "co", "con", "setup", "readme", "vsc", "zzqqxx", @"windows\sys", @"c:\windows\li"])
        {
            var times = new double[TimedRuns];
            for (var run = 0; run < times.Length; run++)
            {
                var watch = Stopwatch.StartNew();
                search.Search(indexes, query, limit, cancellationToken);
                times[run] = watch.Elapsed.TotalMilliseconds;
            }

            Array.Sort(times);
            output.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"query {query}: median {times[times.Length / 2]:F0} ms, p95 {times[(times.Length * 95 / 100) - 1]:F0} ms"));
        }
    }
}
