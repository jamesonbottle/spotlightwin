using Spotlight.Core.Models;

namespace Spotlight.Core;

/// <summary>The list shown before anything is typed, with the saved items pinned above it.</summary>
public static class PinnedList
{
    /// <summary>
    /// The saved items A-Z under one heading, then every app under another; only the apps, without
    /// headings, when nothing is saved.
    /// </summary>
    public static IReadOnlyList<SearchItem> Arrange(
        IReadOnlyList<SearchItem> saved, IReadOnlyList<SearchItem> apps, string pinnedTitle, string allTitle)
    {
        ArgumentNullException.ThrowIfNull(saved);

        var all = AppList.Sort(apps);
        return saved.Count == 0
            ? all
            : [Header("header:pinned", pinnedTitle), .. AppList.Sort(saved), Header("header:all", allTitle), .. all];
    }

    private static SearchItem Header(string id, string title) =>
        new(id, title, Category.App) { IsHeader = true };
}
