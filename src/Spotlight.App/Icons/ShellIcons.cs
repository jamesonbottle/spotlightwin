using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Spotlight.App.Apps;
using Spotlight.App.Options;
using Spotlight.Core.Models;

namespace Spotlight.App.Icons;

/// <summary>Result icons, read off the UI thread and kept. Used from the UI thread only.</summary>
internal sealed class ShellIcons(UiOptions options)
{
    private readonly Dictionary<(string Name, int Size), Task<ImageSource?>> _cache = [];

    /// <summary>Scale of the monitor the window is on.</summary>
    public double Scale { get; set; } = 1;

    /// <returns>Null when the shell has no icon; a finished task when the icon was read before.</returns>
    public Task<ImageSource?> GetAsync(SearchItem item)
    {
        var size = (int)Math.Round((double)Application.Current.Resources["GlyphSize"] * Scale);
        var key = (AppsFolder.ParsingName(item), size);
        if (!_cache.TryGetValue(key, out var icon))
        {
            if (_cache.Count >= options.IconCacheSize)
            {
                _cache.Clear();
            }

            var source = Math.Max(size, (int)(double)Application.Current.Resources["IconSourceSize"]);
            _cache[key] = icon = LoadAsync(key.Item1, size, source);
        }

        return icon;
    }

    private static async Task<ImageSource?> LoadAsync(string parsingName, int size, int source)
    {
        try
        {
            var image = await StaTask.Run(() => ShellImage.Read(parsingName, source)?.Fit(size));
            if (image is null)
            {
                return null;
            }

            var bitmap = new WriteableBitmap(image.Width, image.Height);
            image.Pixels.CopyTo(bitmap.PixelBuffer);
            return bitmap;
        }
        catch (Exception exception) when (exception
            is COMException or IOException or ArgumentException or UnauthorizedAccessException)
        {
            // The type glyph stays.
            return null;
        }
    }
}
