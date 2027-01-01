namespace Spotlight.Core.Options;

public sealed class SearchOptions
{
    /// <summary>Most rows shown at once.</summary>
    public int MaxResults { get; set; } = 8;

    /// <summary>Apps listed above the others when the most used are put on top.</summary>
    public int MostUsedApps { get; set; } = 10;

    /// <summary>Files asked of the indexer, so launch history has something to reorder.</summary>
    public int FileCandidates { get; set; } = 64;
}
