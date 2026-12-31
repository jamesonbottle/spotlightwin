using Spotlight.Core.Imaging;
using Xunit;

namespace Spotlight.Core.Tests;

public sealed class IconPixelsTests
{
    [Fact]
    public void StraightAlphaIsPremultiplied()
    {
        byte[] pixels = [255, 255, 255, 128, 10, 20, 30, 255];

        IconPixels.Premultiply(pixels);

        Assert.Equal([128, 128, 128, 128, 10, 20, 30, 255], pixels);
    }

    [Fact]
    public void PremultipliedPixelsAreLeftAlone()
    {
        byte[] pixels = [64, 64, 64, 128];

        IconPixels.Premultiply(pixels);

        Assert.Equal([64, 64, 64, 128], pixels);
    }

    [Fact]
    public void ShrinkingAveragesTheCoveredArea()
    {
        // Three pixels in a row into two: each takes one and a half.
        byte[] pixels = [0, 0, 0, 255, 90, 90, 90, 255, 180, 180, 180, 255];

        var result = IconPixels.Shrink(pixels, 3, 1, 2, 1);

        Assert.Equal([30, 30, 30, 255, 150, 150, 150, 255], result);
    }

    [Fact]
    public void AnIconWithoutAlphaIsNotDrawnAsNothing()
    {
        byte[] pixels = [10, 20, 30, 0, 0, 0, 0, 0];

        IconPixels.Premultiply(pixels);

        Assert.Equal([10, 20, 30, byte.MaxValue, 0, 0, 0, 0], pixels);
    }
}
