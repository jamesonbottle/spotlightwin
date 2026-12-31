using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core;

/// <summary>What can be run as administrator.</summary>
public static class Elevation
{
    public static bool Offers(SearchItem item, FileTypeOptions fileTypes)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(fileTypes);

        // An installed app has no path; anything with one is judged by its file.
        return !item.IsNotice
            && (item.IsCommand
                || (item.Category == Category.App && item.Path.Length == 0 && item.ShellName.Length == 0)
                || fileTypes.IsElevatable(item.Path));
    }
}
