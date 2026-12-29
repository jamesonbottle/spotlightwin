namespace Spotlight.Indexer.Ntfs;

/// <summary>One record of the master file table or the change journal, without its name.</summary>
public readonly record struct UsnEntry(ulong Id, ulong ParentId, uint Reason, bool IsDirectory);

public delegate void UsnVisitor(in UsnEntry entry, ReadOnlySpan<char> name);
