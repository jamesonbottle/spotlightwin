using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Spotlight.App.Apps;
using Spotlight.App.Options;
using Spotlight.Core;
using Spotlight.Core.Imaging;
using Spotlight.Core.Models;

namespace Spotlight.App.Icons;

/// <summary>
/// Result icons, read off the UI thread and kept; those of apps are also read ahead and stored between
/// runs. Used from the UI thread only.
/// </summary>
internal sealed class ShellIcons(UiOptions options)
{
    private const string ControlPanelFile = "control.exe";

    private readonly Dictionary<(string Name, int Size), Task<ImageSource?>> _bitmaps = [];
    private readonly ConcurrentDictionary<string, IconData> _pixels = new(StringComparer.Ordinal);
    // Read from the shell in this run: a stored icon may be from before a program was updated.
    private readonly ConcurrentDictionary<string, bool> _verified = new(StringComparer.Ordinal);
    private readonly IconStore _store = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), UserData.FolderName));

    private Task? _loading;
    private IReadOnlyList<SearchItem>? _wanted;
    private bool _warming;

    public event EventHandler? CachingChanged;

    /// <summary>True while icons that were never stored are being read ahead.</summary>
    public bool IsCaching { get; private set; }

    /// <summary>Scale of the monitor the window is on.</summary>
    public double Scale { get; set; } = 1;

    /// <returns>Null when the shell has no icon; a finished task when the icon was read before.</returns>
    public Task<ImageSource?> GetAsync(SearchItem item)
    {
        var size = (int)Math.Round((double)Application.Current.Resources["GlyphSize"] * Scale);
        var key = (NameOf(item), size);

        // A load that failed is not kept: the shell may answer the next time.
        if (!_bitmaps.TryGetValue(key, out var icon) || HasFailed(icon))
        {
            if (_bitmaps.Count >= options.IconCacheSize)
            {
                _bitmaps.Clear();
            }

            _bitmaps[key] = icon = LoadAsync(item, size, SourceSize(size));
        }

        return icon;
    }

    /// <summary>
    /// Reads the icons of these items ahead of their rows, so that a row shows its icon at once. A call
    /// made while one is running is taken up when that one ends.
    /// </summary>
    public async Task WarmAsync(IReadOnlyList<SearchItem> items)
    {
        _wanted = items;
        if (_warming)
        {
            return;
        }

        _warming = true;
        try
        {
            await (_loading ??= Task.Run(Load));
            while (_wanted is { } wanted)
            {
                _wanted = null;
                await WarmOnceAsync(wanted);
            }
        }
        finally
        {
            _warming = false;
            SetCaching(false);
        }
    }

    private static string NameOf(SearchItem item) =>
        item.ShellName.Length > 0 ? item.ShellName : AppsFolder.ParsingName(item);

    private static int SourceSize(int size) =>
        Math.Max(size, (int)(double)Application.Current.Resources["IconSourceSize"]);

    // Read only once finished, so nothing waits here.
    private static bool HasFailed(Task<ImageSource?> icon) =>
        icon.IsCompleted && (!icon.IsCompletedSuccessfully || icon.Result is null);

    private void Load()
    {
        foreach (var (key, icon) in _store.Load())
        {
            _pixels.TryAdd(key, icon);
        }
    }

    private async Task WarmOnceAsync(IReadOnlyList<SearchItem> items)
    {
        var size = (int)Math.Round((double)Application.Current.Resources["GlyphSize"] * Scale);
        var source = SourceSize(size);
        var keyed = items.Select(item => (Item: item, Key: IconStore.KeyOf(NameOf(item), source))).ToArray();
        var due = keyed.Where(entry => !_verified.ContainsKey(entry.Key)).ToArray();
        if (due.Length == 0)
        {
            return;
        }

        // Stored icons are checked without a word; only missing ones are worth showing.
        SetCaching(due.Any(entry => !_pixels.ContainsKey(entry.Key)));
        var changed = await StaTask.Run(() =>
        {
            // The window and what is typed come first.
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            var differing = new List<string>();
            foreach (var (item, key) in due)
            {
                if (Read(item, source) is { } icon && Keep(key, icon))
                {
                    differing.Add(NameOf(item));
                }

                _verified.TryAdd(key, true);
            }

            if (differing.Count > 0)
            {
                Save(keyed.Select(entry => entry.Key));
            }

            return differing;
        });

        // Bitmaps made from what was stored before are made again when next asked for.
        foreach (var key in _bitmaps.Keys.Where(key => changed.Contains(key.Name)).ToArray())
        {
            _bitmaps.Remove(key);
        }
    }

    private void Save(IEnumerable<string> keys)
    {
        var kept = new Dictionary<string, IconData>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            if (_pixels.TryGetValue(key, out var icon))
            {
                kept[key] = icon;
            }
        }

        try
        {
            _store.Save(kept);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The icons are read again at the next start.
        }
    }

    /// <returns>True when the icon is new or differs from the one kept.</returns>
    private bool Keep(string key, IconData icon)
    {
        var same = _pixels.TryGetValue(key, out var old)
            && old.Width == icon.Width
            && old.Height == icon.Height
            && old.Pixels.Span.SequenceEqual(icon.Pixels.Span);
        _pixels[key] = icon;
        return !same;
    }

    private async Task<ImageSource?> LoadAsync(SearchItem item, int size, int source)
    {
        // Files are neither read ahead nor stored.
        var isApp = item.Category == Category.App;
        var key = IconStore.KeyOf(NameOf(item), source);
        if (isApp && _loading is { } loading)
        {
            await loading;
        }

        if (!isApp || !_pixels.TryGetValue(key, out var icon))
        {
            icon = await StaTask.Run(() => Read(item, source));
            if (icon is null)
            {
                // The type glyph stays.
                return null;
            }

            if (isApp)
            {
                _pixels[key] = icon;
            }
        }

        // Fitting changes the pixels it is given, so it is given a copy.
        var image = new ShellImage(icon.Width, icon.Height, icon.Pixels.ToArray()).Fit(size);
        var bitmap = new WriteableBitmap(image.Width, image.Height);
        image.Pixels.CopyTo(bitmap.PixelBuffer);
        return bitmap;
    }

    // Off the UI thread.
    private static IconData? Read(SearchItem item, int source)
    {
        var image = TryRead(() => item.ShellName.Length > 0
            ? ControlPanelTasks.IconOf(item.ShellName) is { } task ? ShellImage.Read(task, source) : null
            : ShellImage.Read(AppsFolder.ParsingName(item), source));

        // A Windows tool or task is never left blank: it gets the Control Panel's icon.
        if (image is null && (item.ShellName.Length > 0 || ShellLinks.IsLink(item)))
        {
            var controlPanel = Path.Combine(Environment.SystemDirectory, ControlPanelFile);
            image = TryRead(() => ShellImage.Read(controlPanel, source));
        }

        return image is null ? null : new IconData(image.Width, image.Height, image.Pixels);
    }

    private static ShellImage? TryRead(Func<ShellImage?> read)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception
            is COMException or IOException or ArgumentException or UnauthorizedAccessException
            or InvalidCastException or NotImplementedException or OutOfMemoryException)
        {
            return null;
        }
    }

    private void SetCaching(bool caching)
    {
        if (caching != IsCaching)
        {
            IsCaching = caching;
            CachingChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
