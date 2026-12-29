namespace Spotlight.Indexer.Index;

[Flags]
public enum FileFlags : byte
{
    None = 0,
    Directory = 1,
    Removed = 2,
}

/// <summary>One file or folder; its name lives in the <see cref="NameBuffer"/>.</summary>
public struct FileRecord
{
    public ulong Id;
    public ulong ParentId;
    public int NameOffset;
    public ushort NameLength;
    public FileFlags Flags;

    public readonly bool IsDirectory => (Flags & FileFlags.Directory) != 0;

    public readonly bool IsRemoved => (Flags & FileFlags.Removed) != 0;
}
