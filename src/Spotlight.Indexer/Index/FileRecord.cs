namespace Spotlight.Indexer.Index;

[Flags]
public enum EntryTraits : byte
{
    None = 0,
    Directory = 1,
    Removed = 2,
}

/// <summary>One file or folder; its name lives in the <see cref="NameBuffer"/>.</summary>
public record struct FileRecord
{
    public ulong Id { get; set; }

    public ulong ParentId { get; set; }

    public int NameOffset { get; set; }

    public ushort NameLength { get; set; }

    /// <summary>Lets a search skip the name without reading it.</summary>
    public uint Characters { get; set; }

    public EntryTraits Traits { get; set; }

    public readonly bool IsDirectory => (Traits & EntryTraits.Directory) != 0;

    public readonly bool IsRemoved => (Traits & EntryTraits.Removed) != 0;
}
