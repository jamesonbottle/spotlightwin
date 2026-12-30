using Spotlight.Core.Models;
using Spotlight.Core.Options;

namespace Spotlight.Core;

/// <summary>What can be run as administrator.</summary>
public static class Elevation
{
    public static bool Offers(SearchItem item, FileTypeOptions fileTypes) =>
        !item.IsNotice
        && (item.IsCommand || item.Category == Category.App || fileTypes.IsElevatable(item.Path));
}
