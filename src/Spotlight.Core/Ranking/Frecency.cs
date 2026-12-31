using System.Collections.Concurrent;
using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core.Ranking;

/// <summary>Launch counts that fade with time. Safe to read while recording.</summary>
public sealed class Frecency(RankingOptions options)
{
    private readonly ConcurrentDictionary<string, (double Score, DateTimeOffset At)> _launches =
        new(StringComparer.OrdinalIgnoreCase);

    public void RecordLaunch(string id, DateTimeOffset now) =>
        _launches.AddOrUpdate(
            id,
            static (_, state) => (1.0, state.now),
            static (_, last, state) => (state.self.Decay(last, state.now) + 1.0, state.now),
            (self: this, now));

    public double Score(string id, DateTimeOffset now) =>
        _launches.TryGetValue(id, out var last) ? Decay(last, now) : 0.0;

    /// <summary>Everything recorded, for saving between runs.</summary>
    public IReadOnlyList<LaunchRecord> Export() =>
        [.. _launches.Select(pair => new LaunchRecord(pair.Key, pair.Value.Score, pair.Value.At))];

    public void Import(IEnumerable<LaunchRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        foreach (var record in records)
        {
            _launches[record.Id] = (record.Score, record.At);
        }
    }

    private double Decay((double Score, DateTimeOffset At) last, DateTimeOffset now)
    {
        // A clock set back must not inflate the score.
        var age = Math.Max(0.0, (now - last.At) / options.FrecencyHalfLife);
        return last.Score * Math.Pow(0.5, age);
    }
}
