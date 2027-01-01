using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using Spotlight.App.Icons;
using Spotlight.Core.Models;

namespace Spotlight.App.ViewModels;

public sealed partial class ResultRow(
    SearchResult result, string subtitle, string glyph) : ObservableObject
{
    public SearchResult Result { get; } = result;

    public string Title => Result.Item.Name;

    public string Subtitle { get; } = subtitle;

    public bool HasSubtitle => Subtitle.Length > 0;

    public string Glyph { get; } = glyph;

    public bool IsHeader => Result.Item.IsHeader;

    public bool IsEntry => !IsHeader;

    /// <summary>Set for a row that fades in when it is first drawn.</summary>
    internal bool FadesIn { get; set; }

    [ObservableProperty]
    public partial ImageSource? Icon { get; set; }

    [ObservableProperty]
    public partial bool IsLaunching { get; set; }

    internal async Task LoadIconAsync(ShellIcons icons)
    {
        // Asked again each time: the cache answers at once, and the scale may have changed.
        if (!Result.Item.IsNotice && IsEntry)
        {
            Icon = await icons.GetAsync(Result.Item);
        }
    }

    /// <summary>Same identity and same text, so the shown row can stay.</summary>
    public static bool Same(ResultRow x, ResultRow y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);

        return x.Result.Item == y.Result.Item;
    }

    public override string ToString() => Title;
}
