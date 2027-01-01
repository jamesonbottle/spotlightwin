using System.ComponentModel;
using System.IO.Pipes;
using System.Security.Principal;
using Spotlight.App.Options;
using Spotlight.Contracts;
using StreamJsonRpc;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Spotlight.App.Search;

/// <summary>
/// Starts the indexer and keeps the pipe to it. Used from the UI thread only,
/// where every continuation returns.
/// </summary>
internal sealed class IndexerConnection(IndexerOptions options) : IIndexStatus, IDisposable
{
    private readonly CancellationTokenSource _stopped = new();
    private Task? _connecting;
    private NamedPipeClientStream? _pipe;
    private JsonRpc? _rpc;

    public event EventHandler? Changed;

    public event EventHandler? ElevationChanged;

    public bool IsElevating { get; private set; }

    public bool IsIndexing { get; private set; }

    public bool IsConnected => Service is not null && _rpc is { Completion.IsCompleted: false };

    /// <summary>Null until connected, and after the indexer is lost.</summary>
    public ISearchService? Service { get; private set; }

    /// <summary>The user declined UAC or the indexer could not be reached.</summary>
    public bool IsUnavailable { get; private set; }

    /// <summary>Completes once <see cref="Service"/> is set or known to be unavailable.</summary>
    public Task ConnectAsync()
    {
        // An idle indexer leaves; the next request starts another.
        if (_rpc is { Completion.IsCompleted: true })
        {
            Reset();
        }

        if (_connecting is null || (IsUnavailable && _connecting.IsCompleted))
        {
            _connecting = StartAsync();
        }

        return _connecting;
    }

    /// <summary>Forgets the indexer, so that the next request starts one.</summary>
    public void Reset()
    {
        Close();
        _connecting = null;
        IsIndexing = false;
    }

    /// <summary>Lets the indexer go, which makes it exit, and has the query run again.</summary>
    public void Stop()
    {
        Reset();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Forgets a broken pipe, so that the user can retry.</summary>
    public void Lose()
    {
        Close();
        IsUnavailable = true;
        IsIndexing = false;
    }

    public async Task ShutdownAsync()
    {
        if (Service is not { } service)
        {
            return;
        }

        try
        {
            using var timeout = new CancellationTokenSource(options.ShutdownTimeout);
            await service.ShutdownAsync(timeout.Token).WaitAsync(timeout.Token);
        }
        catch (Exception exception) when (IsPipeFailure(exception) || exception is OperationCanceledException)
        {
            // It also exits when this process does.
        }
    }

    public static bool IsPipeFailure(Exception exception) =>
        exception is IOException or ObjectDisposedException or RemoteRpcException or ConnectionLostException;

    public void Dispose()
    {
        _stopped.Cancel();
        Close();
        _stopped.Dispose();
    }

    private async Task StartAsync()
    {
        Close();
        IsUnavailable = false;
        try
        {
            string sid;
            using (var identity = WindowsIdentity.GetCurrent())
            {
                sid = identity.User!.Value;
            }

            bool started;
            SetElevating(true);
            try
            {
                started = await StaTask.Run(() => IndexerStart.Start(sid, options.RegisterTimeout));
            }
            finally
            {
                SetElevating(false);
            }

            if (!started || !await OpenAsync(Protocol.PipeName(sid)))
            {
                Lose();
            }
        }
        catch (Exception exception) when (exception is Win32Exception or TimeoutException or OperationCanceledException
            || IsPipeFailure(exception))
        {
            Lose();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task<bool> OpenAsync(string pipeName)
    {
        _pipe = new NamedPipeClientStream(
            ".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stopped.Token);
        timeout.CancelAfter(options.ConnectTimeout);
        await _pipe.ConnectAsync(timeout.Token);

        // Anyone can create a pipe of this name; nothing is sent unless the indexer serves it.
        if (!IsServedByIndexer(_pipe))
        {
            return false;
        }

        _rpc = new JsonRpc(RpcChannel.CreateHandler(_pipe));
        var service = _rpc.Attach<ISearchService>();
        _rpc.StartListening();

        var status = await service.GetStatusAsync(timeout.Token);
        if (status.ProtocolVersion != Protocol.Version)
        {
            return false;
        }

        Service = service;
        IsIndexing = status.State == IndexState.Indexing;
        if (IsIndexing)
        {
            _ = WatchIndexingAsync(service);
        }

        return true;
    }

    private async Task WatchIndexingAsync(ISearchService service)
    {
        try
        {
            using var timer = new PeriodicTimer(options.StatusInterval);
            while (await timer.WaitForNextTickAsync(_stopped.Token))
            {
                if ((await service.GetStatusAsync(_stopped.Token)).State == IndexState.Ready)
                {
                    break;
                }
            }

            IsIndexing = false;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception exception) when (IsPipeFailure(exception))
        {
            // A pipe closed on purpose is not a lost indexer.
            if (Service != service)
            {
                return;
            }

            Lose();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static unsafe bool IsServedByIndexer(NamedPipeClientStream pipe)
    {
        var added = false;
        try
        {
            pipe.SafePipeHandle.DangerousAddRef(ref added);
            uint server = 0;
            return PInvoke.GetNamedPipeServerProcessId((HANDLE)pipe.SafePipeHandle.DangerousGetHandle(), &server)
                && IndexerProcess.IsRunBy(server);
        }
        finally
        {
            if (added)
            {
                pipe.SafePipeHandle.DangerousRelease();
            }
        }
    }

    private void SetElevating(bool elevating)
    {
        IsElevating = elevating;
        ElevationChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Close()
    {
        Service = null;
        _rpc?.Dispose();
        _rpc = null;
        _pipe?.Dispose();
        _pipe = null;
    }
}
