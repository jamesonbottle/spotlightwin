using PolyType;

namespace Spotlight.Contracts;

public enum IndexState
{
    Indexing = 0,
    Ready = 1,
}

/// <param name="ProtocolVersion">Must equal <see cref="Protocol.Version"/> on both ends.</param>
/// <param name="State">Whether search covers all volumes yet.</param>
/// <param name="EntryCount">Files and folders indexed so far.</param>
/// <param name="SkippedVolumes">Fixed volumes that are not indexed, such as non-NTFS ones.</param>
[GenerateShape]
public sealed partial record IndexStatus(
    int ProtocolVersion, IndexState State, int EntryCount, IReadOnlyList<string> SkippedVolumes);
