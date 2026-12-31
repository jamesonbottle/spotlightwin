namespace Spotlight.Core.Imaging;

/// <summary>Cleans up icon pixels: 32-bit BGRA, top row first.</summary>
public static class IconPixels
{
    private const int BytesPerPixel = 4;
    private const int Alpha = 3;

    /// <summary>
    /// Scales the colors by the alpha where that has not been done: a color above its alpha
    /// cannot be premultiplied, and drawn as such it leaves a bright halo.
    /// </summary>
    public static void Premultiply(Span<byte> pixels)
    {
        if (!HasAlpha(pixels))
        {
            // An icon with no alpha at all would be drawn as nothing: what has a color is opaque.
            for (var at = 0; at < pixels.Length; at += BytesPerPixel)
            {
                if ((pixels[at] | pixels[at + 1] | pixels[at + 2]) != 0)
                {
                    pixels[at + Alpha] = byte.MaxValue;
                }
            }

            return;
        }

        if (!IsStraight(pixels))
        {
            return;
        }

        for (var at = 0; at < pixels.Length; at += BytesPerPixel)
        {
            int alpha = pixels[at + Alpha];
            for (var channel = 0; channel < Alpha; channel++)
            {
                pixels[at + channel] = (byte)(((pixels[at + channel] * alpha) + (byte.MaxValue / 2)) / byte.MaxValue);
            }
        }
    }

    /// <summary>Makes premultiplied pixels smaller, each the average of the area it covers.</summary>
    public static byte[] Shrink(ReadOnlySpan<byte> pixels, int width, int height, int newWidth, int newHeight)
    {
        var result = new byte[newWidth * newHeight * BytesPerPixel];
        var area = width * height;
        Span<int> sum = stackalloc int[BytesPerPixel];
        for (var y = 0; y < newHeight; y++)
        {
            for (var x = 0; x < newWidth; x++)
            {
                sum.Clear();

                // In units of 1/newWidth by 1/newHeight of a source pixel, so all sizes are whole.
                for (var row = y * height / newHeight; row * newHeight < (y + 1) * height; row++)
                {
                    var tall = Math.Min((row + 1) * newHeight, (y + 1) * height) - Math.Max(row * newHeight, y * height);
                    for (var column = x * width / newWidth; column * newWidth < (x + 1) * width; column++)
                    {
                        var wide = Math.Min((column + 1) * newWidth, (x + 1) * width)
                            - Math.Max(column * newWidth, x * width);
                        var from = ((row * width) + column) * BytesPerPixel;
                        for (var channel = 0; channel < BytesPerPixel; channel++)
                        {
                            sum[channel] += pixels[from + channel] * wide * tall;
                        }
                    }
                }

                var to = ((y * newWidth) + x) * BytesPerPixel;
                for (var channel = 0; channel < BytesPerPixel; channel++)
                {
                    result[to + channel] = (byte)((sum[channel] + (area / 2)) / area);
                }
            }
        }

        return result;
    }

    private static bool HasAlpha(ReadOnlySpan<byte> pixels)
    {
        for (var at = 0; at < pixels.Length; at += BytesPerPixel)
        {
            if (pixels[at + Alpha] != 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsStraight(ReadOnlySpan<byte> pixels)
    {
        for (var at = 0; at < pixels.Length; at += BytesPerPixel)
        {
            var alpha = pixels[at + Alpha];
            if (pixels[at] > alpha || pixels[at + 1] > alpha || pixels[at + 2] > alpha)
            {
                return true;
            }
        }

        return false;
    }
}
