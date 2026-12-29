namespace Spotlight.Indexer.Ntfs;

/// <summary>A fixed volume.</summary>
/// <param name="Root">Root path with a trailing separator.</param>
/// <param name="Serial">Tells a reformatted or swapped volume apart.</param>
/// <param name="IsNtfs">Only NTFS volumes can be indexed.</param>
public sealed record VolumeInfo(string Root, uint Serial, bool IsNtfs);
