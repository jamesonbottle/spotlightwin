using Spotlight.Core;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class PointerRestTests
{
    private static PointerRest At100()
    {
        var rest = new PointerRest();
        rest.Start(100, 100);
        return rest;
    }

    [Theory]
    [InlineData(100, 100, true)]
    [InlineData(104, 96, true)]
    [InlineData(105, 100, false)]
    [InlineData(100, 95, false)]
    public void ASmallNudgeIsStillAtRest(int x, int y, bool resting) =>
        Assert.Equal(resting, At100().IsResting(x, y, 4, 4));

    [Fact]
    public void ComingBackDoesNotRestAgain()
    {
        var rest = At100();
        rest.IsResting(200, 100, 4, 4);

        Assert.False(rest.IsResting(100, 100, 4, 4));
    }

    [Fact]
    public void NothingRestsBeforeItStartsOrAfterItEnds()
    {
        Assert.False(new PointerRest().IsResting(0, 0, 4, 4));

        var rest = At100();
        rest.End();

        Assert.False(rest.IsResting(100, 100, 4, 4));
    }
}
