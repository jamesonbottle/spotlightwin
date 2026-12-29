using Spotlight.Contracts;
using Spotlight.Indexer.Ipc;
using Xunit;

namespace Spotlight.Indexer.Tests;

public sealed class LoopbackCheckTests
{
    [Fact]
    public async Task RoundTripReturnsProtocolVersion()
    {
        var version = await LoopbackCheck.GetProtocolVersionAsync(TestContext.Current.CancellationToken);

        Assert.Equal(Protocol.Version, version);
    }
}
