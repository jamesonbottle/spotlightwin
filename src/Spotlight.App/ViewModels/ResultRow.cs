using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using Spotlight.App.Icons;
using Spotlight.Core.Models;

namespace Spotlight.App.ViewModels;

public sealed partial class ResultRow(
    SearchResult result, string subtitle, string glyph) : ObservableObject
{
    public SearchResult Result { get; } = result;

    /// <summary>A letter above its apps: shown, never selected or opened.</summary>
    public bool IsHeader { get; init; }

    public bool IsEntry => !IsHeader;

    public string Title => Result.Item.Name;

    public string Subtitle { get; } = subtitle;

    public bool HasSubtitle => Subtitle.Length > 0;

    public string Glyph { get; } = glyph;

    [ObservableProperty]
    public partial ImageSource? Icon { get; set; }

    [ObservableProperty]
    public partial bool IsLaunching { get; set; }

    internal async Task LoadIconAsync(ShellIcons icons)
    {
        // Asked again each time: the cache answers at once, and the scale may have changed.
        if (IsEntry && !Result.Item.IsNotice && !Result.Item.IsCommand)
        {
            Icon = await icons.GetAsync(Result.Item);
        }
    }

    /// <summary>Same identity and same text, so the shown row can stay.</summary>
    public static bool Same(ResultRow x, ResultRow y) => x.Result.Item == y.Result.Item;

    public override string ToString() => Title;
}
