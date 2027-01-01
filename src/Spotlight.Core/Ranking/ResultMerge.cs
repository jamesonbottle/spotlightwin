using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core.Ranking;

/// <summary>Adds later sources' results below the rows already on screen, each entry once.</summary>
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

        var listed = shown.Select(result => result.Item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // A notice keeps its place even when matches fill the list.
        var notices = late.Where(result => result.Item.IsNotice).ToArray();
        var matches = shown.Concat(late.Where(result => !result.Item.IsNotice && !listed.Contains(result.Item.Id) && !apps.Covers(result.Item)));
        return [.. matches.Take(limit - notices.Length), .. notices];
    }

    /// <summary>
    /// The rows to show while later sources are still searching: what has arrived, then the files
    /// already on screen, which stay until their replacements are ready.
    /// </summary>
    public static IReadOnlyList<SearchResult> Hold(
        IReadOnlyList<SearchResult> arrived,
        IReadOnlyList<SearchResult> onScreen,
        int limit,
        FileTypeOptions fileTypes) =>
        Append(arrived, onScreen.Where(result => ResultFade.IsFile(result.Item)).ToArray(), limit, fileTypes);
}
