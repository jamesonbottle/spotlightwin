using System.IO.Pipes;
using Spotlight.Contracts;
using StreamJsonRpc;

namespace Spotlight.Indexer.Ipc;

/// <summary>
/// One RPC round trip over a real named pipe inside this process. Proves that the
/// published binary can serialize, dispatch and proxy without a JIT.
/// </summary>
public static class LoopbackCheck
{
    private const PipeOptions Options = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;

    public static async Task<int> GetProtocolVersionAsync(CancellationToken cancellationToken)
    {
        var pipeName = $"{Protocol.PipeNamePrefix}.{Guid.NewGuid():N}";
        await using var server = new NamedPipeServerStream(
            pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, Options | PipeOptions.FirstPipeInstance);
        await using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, Options);

        var connected = server.WaitForConnectionAsync(cancellationToken);
        await client.ConnectAsync(cancellationToken);
        await connected;

        using var serverRpc = new JsonRpc(RpcChannel.CreateHandler(server));
        serverRpc.AddLocalRpcTarget(
            RpcTargetMetadata.FromShape<IProtocolService>(), new ProtocolService(), null);
        serverRpc.StartListening();

        using var clientRpc = new JsonRpc(RpcChannel.CreateHandler(client));
        var proxy = clientRpc.Attach<IProtocolService>();
        clientRpc.StartListening();

        return await proxy.GetProtocolVersionAsync(cancellationToken);
    }
}
