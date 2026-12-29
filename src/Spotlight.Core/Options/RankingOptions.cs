namespace Spotlight.Core.Options;

public sealed class RankingOptions
{
    /// <summary>Time after which a past launch counts half as much.</summary>
    public TimeSpan FrecencyHalfLife { get; set; } = TimeSpan.FromDays(14);
}
