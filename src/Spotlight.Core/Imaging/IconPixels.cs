namespace Spotlight.Core.Imaging;

/// <summary>Cleans up icon pixels: 32-bit BGRA, top row first.</summary>
public static class IconPixels
{
    private const int BytesPerPixel = 4;
    private const int Alpha = 3;

    // Fainter than this is shadow or margin, not part of the picture.
    private const int VisibleAlpha = 16;

    /// <summary>
    /// Scales the colors by the alpha where that has not been done: a color above its alpha
    /// cannot be premultiplied, and drawn as such it leaves a bright halo.
    /// </summary>
    public static void Premultiply(Span<byte> pixels)
    {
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

    /// <summary>
    /// The smallest centered square that holds everything visible. An image with nothing visible
    /// keeps its longer side.
    /// </summary>
    public static (byte[] Pixels, int Side) CropToContent(ReadOnlySpan<byte> pixels, int width, int height)
    {
        int left = width, top = height, right = -1, bottom = -1;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (pixels[(((y * width) + x) * BytesPerPixel) + Alpha] >= VisibleAlpha)
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
            }
        }

        if (right < 0)
        {
            (left, top, right, bottom) = (0, 0, width - 1, height - 1);
        }

        var side = Math.Max(right - left, bottom - top) + 1;
        // Where the square reaches past the image it stays transparent.
        var startX = (left + right + 1 - side) / 2;
        var startY = (top + bottom + 1 - side) / 2;
        var square = new byte[side * side * BytesPerPixel];
        var from = Math.Max(startX, 0);
        var length = (Math.Min(startX + side, width) - from) * BytesPerPixel;
        for (var y = Math.Max(startY, 0); y < Math.Min(startY + side, height); y++)
        {
            pixels.Slice(((y * width) + from) * BytesPerPixel, length)
                .CopyTo(square.AsSpan(((((y - startY) * side) + from - startX)) * BytesPerPixel));
        }

        return (square, side);
    }

    /// <summary>Scales premultiplied pixels, each the average of the area it covers.</summary>
    public static byte[] Resize(ReadOnlySpan<byte> pixels, int width, int height, int newWidth, int newHeight)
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
