using Xunit;

namespace Spotlight.Core.Tests;

public sealed class ScrollSpringTests
{
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(16);

    [Fact]
    public void GathersSpeedFromRest()
    {
        var spring = new ScrollSpring(16) { Target = 96 };

        spring.Advance(Frame);
        var first = spring.Position;
        spring.Advance(Frame);

        Assert.True(spring.Position - first > first);
    }

    [Fact]
    public void ArrivesWithoutPassingTheTarget()
    {
        var spring = new ScrollSpring(16) { Target = 96 };

        for (var frame = 0; frame < 120; frame++)
        {
            spring.Advance(Frame);
            Assert.InRange(spring.Position, 0, 96);
        }

        Assert.True(spring.IsAtRest);
        Assert.Equal(96, spring.Position);
    }

    [Fact]
    public void KeepsItsSpeedWhenTheTargetMovesOn()
    {
        var moving = new ScrollSpring(16) { Target = 96 };
        moving.Advance(TimeSpan.FromMilliseconds(50));
        var before = moving.Position;
        moving.Target = 192;
        moving.Advance(Frame);

        var still = new ScrollSpring(16);
        still.Reset(before);
        still.Target = 192;
        still.Advance(Frame);

        Assert.True(moving.Position > still.Position);
    }
}
