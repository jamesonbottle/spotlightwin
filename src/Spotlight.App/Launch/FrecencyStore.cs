using System.Globalization;
using Spotlight.Core.Models;
using Spotlight.Core.Ranking;

namespace Spotlight.App.Launching;

/// <summary>Keeps launch history in the user's local app data.</summary>
internal sealed class FrecencyStore(Frecency frecency)
{
    private const char Separator = '\t';

    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Spotlight", "launches.tsv");

    public void Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                frecency.Import(File.ReadLines(_path).Select(Parse).OfType<LaunchRecord>());
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // History only refines the order; start without it.
        }
    }

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        var lines = frecency.Export().Select(record => string.Create(
            CultureInfo.InvariantCulture,
            $"{record.Id}{Separator}{record.Score}{Separator}{record.At.UtcTicks}"));
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temporary = _path + ".tmp";
        await File.WriteAllLinesAsync(temporary, lines, cancellationToken);
        File.Move(temporary, _path, overwrite: true);
    }

    private static LaunchRecord? Parse(string line)
    {
        var parts = line.Split(Separator);
        return parts.Length == 3
            && double.TryParse(parts[1], CultureInfo.InvariantCulture, out var score)
            && long.TryParse(parts[2], CultureInfo.InvariantCulture, out var ticks)
            && ticks >= 0 && ticks <= DateTimeOffset.MaxValue.Ticks
                ? new LaunchRecord(parts[0], score, new DateTimeOffset(ticks, TimeSpan.Zero))
                : null;
    }
}
