using PolyType;
using StreamJsonRpc;

namespace Spotlight.Contracts;

/// <summary>What the elevated indexer offers. It can read names and nothing else.</summary>
[JsonRpcContract]
[GenerateShape(IncludeMethods = MethodShapeFlags.PublicInstance)]
public partial interface ISearchService
{
    /// <summary>At most <paramref name="limit"/> files and folders, best first.</summary>
    Task<IReadOnlyList<FileHit>> SearchAsync(string query, int limit, CancellationToken cancellationToken);

    Task<IndexStatus> GetStatusAsync(CancellationToken cancellationToken);

    Task ShutdownAsync(CancellationToken cancellationToken);
}
