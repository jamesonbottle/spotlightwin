using Spotlight.Core;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class WheelNotchesTests
{
    [Theory]
    [InlineData(1, 120)]
    [InlineData(-1, -120)]
    [InlineData(3, 360)]
    public void AWholeTurnCountsAtOnce(int notches, int delta) =>
        Assert.Equal(notches, new WheelNotches().Add(delta));

    [Fact]
    public void PartsAddUpToANotch()
    {
        var wheel = new WheelNotches();

        Assert.Equal(new[] { 0, 0, 1, 0 }, new[] { wheel.Add(40), wheel.Add(40), wheel.Add(40), wheel.Add(40) });
    }

    [Fact]
    public void TurningBackDropsWhatWasLeft()
    {
        var wheel = new WheelNotches();
        wheel.Add(100);

        Assert.Equal(0, wheel.Add(-100));
        Assert.Equal(-1, wheel.Add(-20));
    }
}
