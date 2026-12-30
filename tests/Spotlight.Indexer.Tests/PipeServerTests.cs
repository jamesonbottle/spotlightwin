using System.IO.Pipes;
using System.Security.Principal;
using Spotlight.Contracts;
using Spotlight.Core;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Ranking;
using Spotlight.Indexer.Index;
using Spotlight.Indexer.Ipc;
using Spotlight.Indexer.Ntfs;
using StreamJsonRpc;
using Xunit;

namespace Spotlight.Indexer.Tests;

public sealed class PipeServerTests
{
    private static IndexService Service(TimeProvider? time = null) => new(
        [new VolumeInfo(@"Y:\", 1, IsNtfs: false)],
        new IndexSearch(
            new CategoryCatalog(new FileTypeOptions()),
            new NoiseFilter(new NoiseOptions()),
            SortKey.CreateDefault()),
        new SnapshotStore(Path.Combine(Path.GetTempPath(), "spotlight-unused")),
        new IndexOptions(),
        () => { },
        time ?? TimeProvider.System);

    private static SecurityIdentifier CurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.User!;
    }

    [Fact]
    public async Task ExpectedProgramGetsAnswers()
    {
        var token = TestContext.Current.CancellationToken;
        var name = $"{Protocol.PipeNamePrefix}.{Guid.NewGuid():N}";
        await using var server = new PipeServer(name, CurrentUser(), Environment.ProcessPath!);
        var serving = server.ServeAsync(Service(), token);
        await using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(token);
        using var rpc = new JsonRpc(RpcChannel.CreateHandler(client));
        var proxy = rpc.Attach<ISearchService>();
        rpc.StartListening();

        var status = await proxy.GetStatusAsync(token);
        var hits = await proxy.SearchAsync("probe", 8, token);

        Assert.Equal(Protocol.Version, status.ProtocolVersion);
        Assert.Equal(@"Y:\", Assert.Single(status.SkippedVolumes));
        Assert.Empty(hits);
    }

    [Fact]
    public async Task ARequestRestartsTheIdleTime()
    {
        var time = new ManualTime();
        var service = Service(time);

        time.Seconds = 60;
        Assert.Equal(TimeSpan.FromSeconds(60), service.IdleFor);
        await service.GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.Equal(TimeSpan.Zero, service.IdleFor);
    }

    [Fact]
    public async Task TakenNameIsRefused()
    {
        var name = $"{Protocol.PipeNamePrefix}.{Guid.NewGuid():N}";
        await using var first = new PipeServer(name, CurrentUser(), "first");

        Assert.ThrowsAny<Exception>(() => new PipeServer(name, CurrentUser(), "second"));
    }

    private sealed class ManualTime : TimeProvider
    {
        public long Seconds { get; set; }

        public override long TimestampFrequency => 1;

        public override long GetTimestamp() => Seconds;
    }
}
