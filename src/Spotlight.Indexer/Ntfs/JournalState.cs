namespace Spotlight.Indexer.Ntfs;

/// <summary>Which journal a volume has and what it still holds.</summary>
public readonly record struct JournalState(ulong JournalId, long FirstUsn, long NextUsn);
