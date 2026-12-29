namespace Spotlight.Contracts;

/// <summary>Values both processes must agree on.</summary>
public static class Protocol
{
    public const int Version = 1;

    public const string PipeNamePrefix = "Spotlight.Indexer";
}
