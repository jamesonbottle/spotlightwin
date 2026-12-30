using Microsoft.UI.Xaml;
using Spotlight.App.Options;
using Spotlight.Core;
using Spotlight.Core.Models;

namespace Spotlight.App.ViewModels;

internal sealed class ResultRowFactory(CategoryCatalog categories, UiOptions options)
{
    /// <summary>The letter above a group of apps.</summary>
    public static ResultRow Header(char letter)
    {
        var item = new SearchItem($"header:{letter}", letter.ToString(), Category.App);
        return new ResultRow(Unranked(item), string.Empty, string.Empty) { IsHeader = true };
    }

    /// <summary>A row that no query ranked: a listed app or a typed command.</summary>
    public ResultRow Create(SearchItem item) => Create(Unranked(item));

    public ResultRow Create(SearchResult result)
    {
        var item = result.Item;
        if (item.IsNotice)
        {
            return new ResultRow(
                result, string.Empty, (string)Application.Current.Resources["GlyphAdmin"]);
        }

        // An app is known by its name, wherever its shortcut is kept.
        var folder = item.Path.Length == 0 || item.Category == Category.App ? string.Empty : Path.GetDirectoryName(item.Path) ?? string.Empty;
        return new ResultRow(
            result,
            PathText.TrimMiddle(folder, options.MaxSubtitleLength),
            (string)Application.Current.Resources[categories.GlyphKeyFor(item)]);
    }

    private static SearchResult Unranked(SearchItem item) => new(item, MatchKind.None, IsNoisy: false, Frecency: 0);
}
