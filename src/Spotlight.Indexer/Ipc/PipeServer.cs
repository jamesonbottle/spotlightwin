using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using Spotlight.Contracts;
using StreamJsonRpc;

namespace Spotlight.Indexer.Ipc;

/// <summary>The one pipe, open to one user and one program.</summary>
public sealed class PipeServer : IAsyncDisposable
{
    private readonly NamedPipeServerStream _pipe;
    private readonly string _clientPath;

    /// <summary>Creates the pipe; fails when the name is already taken.</summary>
    public PipeServer(string pipeName, SecurityIdentifier user, string clientPath)
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.ReadWrite, AccessControlType.Allow));
        using (var identity = WindowsIdentity.GetCurrent())
        {
            security.AddAccessRule(
                new PipeAccessRule(identity.User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        }

        _pipe = NamedPipeServerStreamAcl.Create(
            pipeName,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance,
            0,
            0,
            security);
        _clientPath = clientPath;
    }

    /// <summary>Serves the first client that passes the check, until it leaves.</summary>
    public async Task ServeAsync(ISearchService service, CancellationToken cancellationToken)
    {
        while (true)
        {
            await _pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
            if (ClientCheck.IsProgram(_pipe.SafePipeHandle, _clientPath))
            {
                break;
            }

            _pipe.Disconnect();
        }

        using var rpc = new JsonRpc(RpcChannel.CreateHandler(_pipe));
        rpc.AddLocalRpcTarget(RpcTargetMetadata.FromShape<ISearchService>(), service, null);
        rpc.StartListening();
        await rpc.Completion.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync() => _pipe.DisposeAsync();
}
