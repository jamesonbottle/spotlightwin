using Spotlight.Core.Models;

namespace Spotlight.Core;

/// <summary>Which rows of a changing result list fade: files and folders coming in, and what they replace.</summary>
public static class ResultFade
{
    /// <returns>True for a file or folder result; apps, headings and notices never fade in.</returns>
    public static bool IsFile(SearchItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.Category != Category.App && !item.IsHeader && !item.IsNotice;
    }

    /// <param name="shown">The rows on screen.</param>
    /// <param name="wanted">The rows about to be shown.</param>
    /// <param name="settled">The rows of the last complete results: those coming back do not fade in again.</param>
    /// <param name="filesPending">True while file results are still on their way.</param>
    /// <returns>Places in <paramref name="wanted"/> that fade in, and in <paramref name="shown"/> that fade out.</returns>
    public static (IReadOnlyList<int> In, IReadOnlyList<int> Out) Plan(
        IReadOnlyList<SearchItem> shown,
        IReadOnlyList<SearchItem> wanted,
        IReadOnlySet<SearchItem> settled,
        bool filesPending)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(settled);

        var before = shown.ToHashSet();
        var after = wanted.ToHashSet();
        var coming = new List<int>();
        for (var index = 0; index < wanted.Count; index++)
        {
            if (IsFile(wanted[index]) && !before.Contains(wanted[index]) && !settled.Contains(wanted[index]))
            {
                coming.Add(index);
            }
        }

        // A place left empty while files are pending is about to be theirs.
        var going = new List<int>();
        for (var index = 0; index < shown.Count; index++)
        {
            if (!after.Contains(shown[index])
                && (index < wanted.Count ? coming.Contains(index) : filesPending))
            {
                going.Add(index);
            }
        }

        return (coming, going);
    }
}
