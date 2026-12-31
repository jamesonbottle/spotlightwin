using Spotlight.Core.Models;

namespace Spotlight.Core;

/// <summary>Which results can be shown in their folder: files, not apps or folders.</summary>
public static class FileLocation
{
    public static bool Offers(SearchItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.Path.Length > 0 && item.Category is Category.File or Category.LooseExecutable;
    }
}
