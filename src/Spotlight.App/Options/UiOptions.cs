namespace Spotlight.App.Options;

public sealed class UiOptions
{
    /// <summary>The app list is read again on show when older than this.</summary>
    public TimeSpan AppRefreshAge { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Longest subtitle before a path is trimmed in the middle.</summary>
    public int MaxSubtitleLength { get; set; } = 72;

    /// <summary>Drawn icons kept before they are made again; above the count of apps and Windows tools.</summary>
    public int IconCacheSize { get; set; } = 2048;
}
