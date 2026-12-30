namespace Spotlight.Core.Options;

public sealed class IndexOptions
{
    /// <summary>How often the change journals are read.</summary>
    public TimeSpan JournalInterval { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>How often a changed index is saved while running.</summary>
    public TimeSpan SnapshotInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>The indexer exits after this long without a request.</summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromMinutes(5);
}
