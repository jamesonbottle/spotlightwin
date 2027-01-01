using Spotlight.Core.Models;

namespace Spotlight.Core;

/// <summary>
/// The list shown before anything is typed, with the saved items and the most used apps above it.
/// </summary>
public static class PinnedList
{
    /// <summary>
    /// The saved items A-Z under one heading, the most used apps under another, then every app; only the
    /// apps, without headings, when there is nothing to put above them.
    /// </summary>
    /// <param name="frequent">Most used first, as <see cref="MostUsed"/> gives them.</param>
    public static IReadOnlyList<SearchItem> Arrange(
        IReadOnlyList<SearchItem> saved,
        IReadOnlyList<SearchItem> frequent,
        IReadOnlyList<SearchItem> apps,
        ListTitles titles)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(frequent);
        ArgumentNullException.ThrowIfNull(titles);

        var all = AppList.Sort(apps);
        if (saved.Count == 0 && frequent.Count == 0)
        {
            return all;
        }

        var list = new List<SearchItem>();
        if (saved.Count > 0)
        {
            list.Add(Header("header:pinned", titles.Pinned));
            list.AddRange(AppList.Sort(saved));
        }

        if (frequent.Count > 0)
        {
            list.Add(Header("header:frequent", titles.MostUsed));
            list.AddRange(frequent);
        }

        list.Add(Header("header:all", titles.All));
        list.AddRange(all);
        return list;
    }

    /// <summary>The apps opened most, best first; those never opened and those saved are left out.</summary>
    public static IReadOnlyList<SearchItem> MostUsed(
        IReadOnlyList<SearchItem> apps,
        IReadOnlyList<SearchItem> saved,
        Func<SearchItem, double> score,
        int count)
    {
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(score);

        var pinned = saved.Select(item => item.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return
        [
            .. apps
                .Where(app => !pinned.Contains(app.Id))
                .Select(app => (App: app, Score: score(app)))
                .Where(scored => scored.Score > 0)
                .OrderByDescending(scored => scored.Score)
                .ThenBy(scored => scored.App.Name, StringComparer.OrdinalIgnoreCase)
                .Take(count)
                .Select(scored => scored.App),
        ];
    }

    private static SearchItem Header(string id, string title) =>
        new(id, title, Category.App) { IsHeader = true };
}
