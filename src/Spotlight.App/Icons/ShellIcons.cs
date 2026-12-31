using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Spotlight.App.Apps;
using Spotlight.App.Options;
using Spotlight.Core;
using Spotlight.Core.Models;

namespace Spotlight.App.Icons;

/// <summary>Result icons, read off the UI thread and kept. Used from the UI thread only.</summary>
internal sealed class ShellIcons(UiOptions options)
{
    private const string ControlPanelFile = "control.exe";

    private readonly Dictionary<(string Name, int Size), Task<ImageSource?>> _cache = [];

    /// <summary>Scale of the monitor the window is on.</summary>
    public double Scale { get; set; } = 1;

    /// <returns>Null when the shell has no icon; a finished task when the icon was read before.</returns>
    public Task<ImageSource?> GetAsync(SearchItem item)
    {
        var size = (int)Math.Round((double)Application.Current.Resources["GlyphSize"] * Scale);
        var key = (item.ShellName.Length > 0 ? item.ShellName : AppsFolder.ParsingName(item), size);

        // A load that failed is not kept: the shell may answer the next time.
        if (!_cache.TryGetValue(key, out var icon) || HasFailed(icon))
        {
            if (_cache.Count >= options.IconCacheSize)
            {
                _cache.Clear();
            }

            var source = Math.Max(size, (int)(double)Application.Current.Resources["IconSourceSize"]);
            _cache[key] = icon = LoadAsync(item, size, source);
        }

        return icon;
    }

    // Read only once finished, so nothing waits here.
    private static bool HasFailed(Task<ImageSource?> icon) =>
        icon.IsCompleted && (!icon.IsCompletedSuccessfully || icon.Result is null);

    private static async Task<ImageSource?> LoadAsync(SearchItem item, int size, int source)
    {
        var image = await TryReadAsync(() => item.ShellName.Length > 0
            ? ControlPanelTasks.IconOf(item.ShellName) is { } task
                ? ShellImage.Read(task, source)?.Fit(size)
                : null
            : ShellImage.Read(AppsFolder.ParsingName(item), source)?.Fit(size));

        // A Windows tool or task is never left blank: it gets the Control Panel's icon.
        if (image is null && (item.ShellName.Length > 0 || ShellLinks.IsLink(item)))
        {
            var controlPanel = Path.Combine(Environment.SystemDirectory, ControlPanelFile);
            image = await TryReadAsync(() => ShellImage.Read(controlPanel, source)?.Fit(size));
        }

        if (image is null)
        {
            // The type glyph stays.
            return null;
        }

        var bitmap = new WriteableBitmap(image.Width, image.Height);
        image.Pixels.CopyTo(bitmap.PixelBuffer);
        return bitmap;
    }

    private static async Task<ShellImage?> TryReadAsync(Func<ShellImage?> read)
    {
        try
        {
            return await StaTask.Run(read);
        }
        catch (Exception exception) when (exception
            is COMException or IOException or ArgumentException or UnauthorizedAccessException
            or InvalidCastException or NotImplementedException or OutOfMemoryException)
        {
            return null;
        }
    }
}
