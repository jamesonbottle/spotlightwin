using CommunityToolkit.Mvvm.ComponentModel;
using Spotlight.Core.Models;

namespace Spotlight.App.ViewModels;

public sealed partial class ResultRow(
    SearchResult result, string subtitle, string glyph, string typeLabel) : ObservableObject
{
    public SearchResult Result { get; } = result;

    public string Title => Result.Item.Name;

    public string Subtitle { get; } = subtitle;

    public bool HasSubtitle => Subtitle.Length > 0;

    public string Glyph { get; } = glyph;

    public string TypeLabel { get; } = typeLabel;

    public bool IsIdle => !IsLaunching;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsLaunching { get; set; }

    /// <summary>Same identity and same text, so the shown row can stay.</summary>
    public static bool Same(ResultRow x, ResultRow y) => x.Result.Item == y.Result.Item;

    public override string ToString() => Title;
}
