namespace Spotlight.App.Options;

public sealed class UiOptions
{
    /// <summary>A search slower than this shows the dots.</summary>
    public TimeSpan SlowSearchThreshold { get; set; } = TimeSpan.FromMilliseconds(150);

    /// <summary>The app list is read again on show when older than this.</summary>
    public TimeSpan AppRefreshAge { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Longest subtitle before a path is trimmed in the middle.</summary>
    public int MaxSubtitleLength { get; set; } = 72;

    /// <summary>Icons kept before the cache starts over.</summary>
    public int IconCacheSize { get; set; } = 512;
}
