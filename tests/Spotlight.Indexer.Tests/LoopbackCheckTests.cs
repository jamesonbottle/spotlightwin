using Spotlight.Indexer.Ipc;
using Xunit;

namespace Spotlight.Indexer.Tests;

public sealed class LoopbackCheckTests
{
    [Fact]
    public async Task RoundTripCarriesResults()
    {
        var hits = await LoopbackCheck.SearchAsync("probe", TestContext.Current.CancellationToken);

        Assert.Equal("probe", Assert.Single(hits).Path);
    }
}
