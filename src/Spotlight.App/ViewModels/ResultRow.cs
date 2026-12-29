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

    public bool IsIdle => !IsLaunching;

    /// <summary>The type glyph stands in until there is an icon.</summary>
    public bool HasNoIcon => Icon is null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoIcon))]
    public partial ImageSource? Icon { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsLaunching { get; set; }

    internal async Task LoadIconAsync(ShellIcons icons)
    {
        if (Icon is null && !Result.Item.IsNotice)
        {
            Icon = await icons.GetAsync(Result.Item);
        }
    }

    /// <summary>Same identity and same text, so the shown row can stay.</summary>
    public static bool Same(ResultRow x, ResultRow y) => x.Result.Item == y.Result.Item;

    public override string ToString() => Title;
}
