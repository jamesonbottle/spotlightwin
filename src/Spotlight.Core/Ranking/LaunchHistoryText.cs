using System.Globalization;
using Spotlight.Core.Models;

namespace Spotlight.Core.Ranking;

/// <summary>The launch history as text, one tab-separated record per line.</summary>
public static class LaunchHistoryText
{
    private const char Separator = '\t';

    public static string Format(IEnumerable<LaunchRecord> records) =>
        string.Concat(records.Select(record => string.Create(
            CultureInfo.InvariantCulture,
            $"{record.Id}{Separator}{record.Score}{Separator}{record.At.UtcTicks}\n")));

    /// <summary>Lines that are not records are skipped.</summary>
    public static IReadOnlyList<LaunchRecord> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return [.. text.Split('\n').Select(line => ParseLine(line.TrimEnd('\r'))).OfType<LaunchRecord>()];
    }

    private static LaunchRecord? ParseLine(string line)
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
