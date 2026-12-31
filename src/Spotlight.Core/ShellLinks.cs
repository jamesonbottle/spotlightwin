using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Spotlight.Core.Settings;

namespace Spotlight.Core;

/// <summary>Turns the configured shell links into apps.</summary>
public static class ShellLinks
{
    private const string IdPrefix = "link:";

    /// <summary>
    /// The links whose file is in one of the folders; an edition of Windows lacks some of them.
    /// </summary>
    public static IReadOnlyList<SearchItem> Find(
        ShellLinkOptions options, IReadOnlyList<string> folders, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(options);

        var found = new List<SearchItem>();
        foreach (var link in options.Links)
        {
            if (link.Name.Length == 0 || link.File.Length == 0)
            {
                continue;
            }

            if (folders.Select(folder => System.IO.Path.Combine(folder, link.File)).FirstOrDefault(exists) is { } path)
            {
                // With arguments the file is only the host, so it does not stand for that file.
                found.Add(new SearchItem(
                    IdPrefix + link.Name,
                    link.Name,
                    Category.App,
                    path,
                    link.Arguments.Length == 0 ? path : null)
                {
                    Arguments = link.Arguments,
                });
            }
        }

        return found;
    }

    /// <returns>True for an item made from a configured link.</returns>
    public static bool IsLink(SearchItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.Id.StartsWith(IdPrefix, StringComparison.Ordinal);
    }

    /// <summary>Windows tasks as apps, one for each name; entries without a name are left out.</summary>
    public static IReadOnlyList<SearchItem> Tasks(IEnumerable<(string Name, string ShellName)> tasks)
    {
        ArgumentNullException.ThrowIfNull(tasks);

        return
        [
            .. tasks
                .Where(task => !string.IsNullOrWhiteSpace(task.Name) && task.ShellName.Length > 0)
                .DistinctBy(task => task.Name, StringComparer.OrdinalIgnoreCase)
                .Select(task => new SearchItem(task.ShellName, task.Name, Category.App) { ShellName = task.ShellName }),
        ];
    }

    /// <summary>The list shown before anything is typed, with the Windows tools the choice asks for.</summary>
    /// <param name="apps">What is listed as it is; it may hold some of the links.</param>
    /// <param name="used">True for a tool that has been opened.</param>
    public static IReadOnlyList<SearchItem> Listed(
        IReadOnlyList<SearchItem> apps,
        IReadOnlyList<SearchItem> links,
        IReadOnlyList<SearchItem> tasks,
        ToolList choice,
        Func<SearchItem, bool> used)
    {
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(used);

        if (choice == ToolList.Standard)
        {
            return apps;
        }

        SearchItem[] linked = [.. apps, .. NotAmong(links, apps)];
        SearchItem[] all = [.. linked, .. NotAmong(tasks, linked)];
        return choice == ToolList.All
            ? all
            : [.. all.Where(item => !(IsLink(item) || item.ShellName.Length > 0) || used(item))];
    }

    /// <summary>The links no app already stands for, by name or by the file it starts.</summary>
    public static IEnumerable<SearchItem> NotAmong(IReadOnlyList<SearchItem> links, IReadOnlyList<SearchItem> apps)
    {
        var names = apps.Select(app => app.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var targets = apps.Select(app => app.TargetPath).OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return links.Where(link =>
            !names.Contains(link.Name) && (link.TargetPath is null || !targets.Contains(link.TargetPath)));
    }
}
