namespace Spotlight.Indexer.Index;

[Flags]
public enum EntryTraits : byte
{
    None = 0,
    Directory = 1,
    Removed = 2,
}

/// <summary>One file or folder; its name lives in the <see cref="NameBuffer"/>.</summary>
/// <remarks>Ordered widest first, which keeps it at 32 bytes; a volume holds millions.</remarks>
public record struct FileRecord
{
    public ulong Id { get; set; }

    public ulong ParentId { get; set; }

    public int NameOffset { get; set; }

    /// <summary>Lets a search skip the name without reading it.</summary>
    public uint Characters { get; set; }

    /// <summary>Where the parent was last found, plus one; checked before use.</summary>
    public int ParentHint { get; set; }

    public ushort NameLength { get; set; }

    public EntryTraits Traits { get; set; }

    public readonly bool IsDirectory => (Traits & EntryTraits.Directory) != 0;

    public readonly bool IsRemoved => (Traits & EntryTraits.Removed) != 0;
}
