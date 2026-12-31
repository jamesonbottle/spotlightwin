using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core.Ranking;

public sealed class NoiseFilter(NoiseOptions options)
{
    private const char PathSeparator = '\\';

    /// <summary>The noise paths as folder names, for a caller that walks a tree.</summary>
    public IReadOnlyList<string[]> NoiseRuns { get; } = Split(options.PathSegments);

    public IReadOnlyList<string[]> DocumentShortcutRuns { get; } = Split(options.DocumentShortcutPaths);

    public bool IsNoisy(SearchItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return IsNoisy(item.Name, item.Path, item.Category);
    }

    public bool IsNoisy(ReadOnlySpan<char> name, ReadOnlySpan<char> path, Category category)
    {
        foreach (var segments in options.PathSegments)
        {
            if (ContainsSegments(path, segments))
            {
                return true;
            }
        }

        return IsUninstaller(name, category);
    }

    public bool IsUninstaller(ReadOnlySpan<char> name, Category category)
    {
        // A document about uninstalling is not an uninstaller.
        if (category is not (Category.App or Category.LooseExecutable))
        {
            return false;
        }

        var prefixes = options.UninstallerPrefixes;
        for (var index = 0; index < prefixes.Count; index++)
        {
            var prefix = prefixes[index];
            if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The category an entry ranks in, given where it is.</summary>
    public Category RankAs(Category category, ReadOnlySpan<char> path)
    {
        if (category == Category.LooseExecutable)
        {
            foreach (var segments in options.DocumentShortcutPaths)
            {
                if (ContainsSegments(path, segments))
                {
                    return Category.File;
                }
            }
        }

        return category;
    }

    private static string[][] Split(IReadOnlyList<string> paths) =>
        [.. paths.Select(path => path.Split(PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            .Where(run => run.Length > 0)];

    private static bool ContainsSegments(ReadOnlySpan<char> path, ReadOnlySpan<char> segments)
    {
        while (!segments.IsEmpty)
        {
            var index = path.IndexOf(segments, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return false;
            }

            var end = index + segments.Length;
            if ((index == 0 || path[index - 1] == PathSeparator)
                && (end == path.Length || path[end] == PathSeparator))
            {
                return true;
            }

            path = path[(index + 1)..];
        }

        return false;
    }
}
