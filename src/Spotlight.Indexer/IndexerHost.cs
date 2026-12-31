using System.Security.Principal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Spotlight.Contracts;
using Spotlight.Core;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Spotlight.Indexer.Index;
using Spotlight.Indexer.Ipc;
using Spotlight.Indexer.Ntfs;
using StreamJsonRpc;

namespace Spotlight.Indexer;

/// <summary>Wires the server together and runs it while the app stays connected and asks.</summary>
internal static partial class IndexerHost
{
    private const string SettingsFileName = "appsettings.json";

    public static async Task<int> RunAsync(SecurityIdentifier user)
    {
        using var logging = LoggerFactory.Create(builder => builder.AddDebug());
        var logger = logging.CreateLogger(nameof(Indexer));
        var noise = new NoiseOptions();
        var fileTypes = new FileTypeOptions();
        var index = new IndexOptions();
        try
        {
            // Read from the install folder only: this process is elevated.
            var configuration = new ConfigurationBuilder()
                .AddJsonFile(Path.Combine(AppContext.BaseDirectory, SettingsFileName), optional: true)
                .Build();
            configuration.GetSection("Noise").Bind(noise);
            configuration.GetSection("FileTypes").Bind(fileTypes);
            configuration.GetSection("Index").Bind(index);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or InvalidOperationException)
        {
            InvalidConfiguration(logger, SettingsFileName);
            noise = new NoiseOptions();
            fileTypes = new FileTypeOptions();
            index = new IndexOptions();
        }

        using var stop = new CancellationTokenSource();
        try
        {
            var search = new IndexSearch(
                new CategoryCatalog(fileTypes), new NoiseFilter(noise), SortKey.CreateDefault());
            var service = new IndexService(
                Volumes.FindFixed(), search, SnapshotStore.CreateDefault(), index, stop.Cancel, TimeProvider.System);
            var server = new PipeServer(
                Protocol.PipeName(user.Value), user, Path.Combine(AppContext.BaseDirectory, Protocol.AppFileName));
            await using var disposal = server.ConfigureAwait(false);

            var indexing = service.RunAsync(stop.Token);
            var serving = server.ServeAsync(service, stop.Token);
            var idle = WaitUntilIdleAsync(service, index.IdleTimeout, stop.Token);
            // Serving ends when the app closes its end of the pipe.
            await Task.WhenAny(serving, idle).ConfigureAwait(false);
            await stop.CancelAsync().ConfigureAwait(false);
            await Task.WhenAll(serving, indexing).ConfigureAwait(false);
            return 0;
        }
        catch (OperationCanceledException)
        {
            return 0;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException
            or UnauthorizedAccessException or ConnectionLostException)
        {
            // The pipe broke, or its name is taken.
            Stopped(logger, exception.GetType().Name);
            return 1;
        }
    }

    private static async Task WaitUntilIdleAsync(
        IndexService service, TimeSpan timeout, CancellationToken cancellationToken)
    {
        for (var left = timeout - service.IdleFor; left > TimeSpan.Zero; left = timeout - service.IdleFor)
        {
            await Task.Delay(left, cancellationToken).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Invalid configuration, defaults used: {File}")]
    private static partial void InvalidConfiguration(ILogger logger, string file);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Indexer stopped: {Reason}")]
    private static partial void Stopped(ILogger logger, string reason);
}
