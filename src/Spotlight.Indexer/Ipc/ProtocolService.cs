using Spotlight.Contracts;

namespace Spotlight.Indexer.Ipc;

public sealed class ProtocolService : IProtocolService
{
    public Task<int> GetProtocolVersionAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Protocol.Version);
}
