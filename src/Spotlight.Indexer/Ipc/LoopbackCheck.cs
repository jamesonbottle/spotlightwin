using System.IO.Pipes;
using Spotlight.Contracts;
using Spotlight.Core.Models;
using StreamJsonRpc;

namespace Spotlight.Indexer.Ipc;

/// <summary>
/// One RPC round trip over a real named pipe inside this process. Proves that the
/// published binary can serialize, dispatch and proxy without a JIT.
/// </summary>
public static class LoopbackCheck
{
    private const PipeOptions Options = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;

    public static async Task<IReadOnlyList<FileHit>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var pipeName = $"{Protocol.PipeNamePrefix}.{Guid.NewGuid():N}";
        await using var server = new NamedPipeServerStream(
            pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, Options | PipeOptions.FirstPipeInstance);
        await using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, Options);

        var connected = server.WaitForConnectionAsync(cancellationToken);
        await client.ConnectAsync(cancellationToken);
        await connected;

        using var serverRpc = new JsonRpc(RpcChannel.CreateHandler(server));
        serverRpc.AddLocalRpcTarget(RpcTargetMetadata.FromShape<ISearchService>(), new EchoService(), null);
        serverRpc.StartListening();

        using var clientRpc = new JsonRpc(RpcChannel.CreateHandler(client));
        var proxy = clientRpc.Attach<ISearchService>();
        clientRpc.StartListening();

        return await proxy.SearchAsync(query, 1, cancellationToken);
    }

    private sealed class EchoService : ISearchService
    {
        public Task<IReadOnlyList<FileHit>> SearchAsync(string query, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<FileHit>>(
                [new FileHit(query, query, Category.File, MatchKind.Exact, IsNoisy: false)]);

        public Task<IndexStatus> GetStatusAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new IndexStatus(Protocol.Version, IndexState.Ready, 0, []));

        public Task ShutdownAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
