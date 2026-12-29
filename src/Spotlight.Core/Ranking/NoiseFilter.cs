using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core.Ranking;

public sealed class NoiseFilter(NoiseOptions options)
{
    private const char PathSeparator = '\\';

    public bool IsNoisy(SearchItem item) => IsNoisy(item.Name, item.Path, item.Category);

    public bool IsNoisy(ReadOnlySpan<char> name, ReadOnlySpan<char> path, Category category)
    {
        foreach (var segments in options.PathSegments)
        {
            if (ContainsSegments(path, segments))
            {
                return true;
            }
        }

        // A document about uninstalling is not an uninstaller.
        if (category is not (Category.App or Category.LooseExecutable))
        {
            return false;
        }

        foreach (var prefix in options.UninstallerPrefixes)
        {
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
