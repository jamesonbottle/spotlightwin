namespace Spotlight.App.Options;

public sealed class IndexerOptions
{
    /// <summary>How long to wait for the elevated indexer to register its task.</summary>
    public TimeSpan RegisterTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long to wait for a started indexer to answer.</summary>
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>How often to ask whether indexing has finished.</summary>
    public TimeSpan StatusInterval { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>How long quitting waits for the indexer to hear of it.</summary>
    public TimeSpan ShutdownTimeout { get; set; } = TimeSpan.FromSeconds(1);
}
