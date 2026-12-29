using Microsoft.UI.Xaml;
using Microsoft.Windows.ApplicationModel.Resources;
using Spotlight.App.Options;
using Spotlight.Core;
using Spotlight.Core.Models;

namespace Spotlight.App.ViewModels;

internal sealed class ResultRowFactory(CategoryCatalog categories, UiOptions options)
{
    private readonly ResourceLoader _text = new();

    public ResultRow Create(SearchResult result)
    {
        var item = result.Item;
        if (item.IsNotice)
        {
            return new ResultRow(
                result, string.Empty, (string)Application.Current.Resources["GlyphAdmin"], string.Empty);
        }

        var folder = item.Path.Length == 0 ? string.Empty : Path.GetDirectoryName(item.Path) ?? string.Empty;
        return new ResultRow(
            result,
            PathText.TrimMiddle(folder, options.MaxSubtitleLength),
            (string)Application.Current.Resources[categories.GlyphKeyFor(item)],
            _text.GetString(categories[item.Category].LabelKey));
    }
}
