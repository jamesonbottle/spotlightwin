namespace Spotlight.Core.Options;

public sealed class SearchOptions
{
    /// <summary>Most rows shown at once.</summary>
    public int MaxResults { get; set; } = 8;

    /// <summary>Files asked of the indexer, so launch history has something to reorder.</summary>
    public int FileCandidates { get; set; } = 64;
}
