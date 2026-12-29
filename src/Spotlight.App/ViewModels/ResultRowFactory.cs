using Microsoft.UI.Xaml;
using Spotlight.App.Options;
using Spotlight.Core;
using Spotlight.Core.Models;

namespace Spotlight.App.ViewModels;

internal sealed class ResultRowFactory(CategoryCatalog categories, UiOptions options)
{
    public ResultRow Create(SearchResult result)
    {
        var item = result.Item;
        if (item.IsNotice)
        {
            return new ResultRow(
                result, string.Empty, (string)Application.Current.Resources["GlyphAdmin"]);
        }

        var folder = item.Path.Length == 0 ? string.Empty : Path.GetDirectoryName(item.Path) ?? string.Empty;
        return new ResultRow(
            result,
            PathText.TrimMiddle(folder, options.MaxSubtitleLength),
            (string)Application.Current.Resources[categories.GlyphKeyFor(item)]);
    }
}
