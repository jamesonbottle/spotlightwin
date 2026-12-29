using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core.Ranking;

/// <summary>Adds late file results below the rows already on screen.</summary>
public static class ResultMerge
{
    public static IReadOnlyList<SearchResult> Append(
        IReadOnlyList<SearchResult> shown,
        IReadOnlyList<SearchResult> late,
        int limit,
        FileTypeOptions fileTypes)
    {
        var apps = new AppRepresentation(
            shown.Where(result => result.Item.Category == Category.App).Select(result => result.Item), fileTypes);

        return [.. shown.Concat(late.Where(result => !apps.Covers(result.Item))).Take(limit)];
    }
}
