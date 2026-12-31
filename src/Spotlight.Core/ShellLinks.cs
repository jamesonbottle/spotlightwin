using Spotlight.Core.Models;
using Spotlight.Core.Options;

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
