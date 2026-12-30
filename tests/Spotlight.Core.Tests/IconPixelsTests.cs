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

        var result = IconPixels.Resize(pixels, 3, 1, 2, 1);

        Assert.Equal([30, 30, 30, 255, 150, 150, 150, 255], result);
    }

    [Fact]
    public void CutsAwayATransparentMargin()
    {
        // One visible pixel in the middle of 3 by 3.
        var pixels = new byte[3 * 3 * 4];
        pixels.AsSpan(4 * 4, 4).Fill(255);

        var (content, side) = IconPixels.CropToContent(pixels, 3, 3);

        Assert.Equal(1, side);
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, content);
    }

    [Fact]
    public void KeepsTheShapeOfANarrowPicture()
    {
        // A visible column at the left edge: the square reaches past the image.
        var pixels = new byte[2 * 2 * 4];
        pixels.AsSpan(0, 4).Fill(255);
        pixels.AsSpan(2 * 4, 4).Fill(255);

        var (content, side) = IconPixels.CropToContent(pixels, 2, 2);

        Assert.Equal(2, side);
        Assert.Equal(8, content.Count(value => value == 255));
    }
}
