using System.Text.Json.Serialization;

namespace Spotlight.Core.Settings;

/// <summary>What the user can choose. A setting that was never stored keeps the value set here.</summary>
public sealed class AppSettings
{
    // Settable, not init: the JSON source generator would replace a missing init property with false.
    public bool AppsOnly { get; set; } = true;

    /// <summary>
    /// Apps come from the taskbar pins, desktops and Start menu, not the full installed list. It narrows
    /// <see cref="AppsOnly"/>, and is kept but has no effect while that is off.
    /// </summary>
    public bool UserAppsOnly { get; set; }

    /// <summary>Whether <see cref="UserAppsOnly"/> is in effect.</summary>
    [JsonIgnore]
    public bool NarrowsToUserApps => AppsOnly && UserAppsOnly;

    /// <summary>Has no effect under user apps only.</summary>
    public ToolList Tools { get; set; }

    /// <summary>The most used apps lead the list shown before anything is typed.</summary>
    public bool MostUsedFirst { get; set; }

    /// <summary>A tap of the Windows key opens the search window instead of the Start menu.</summary>
    public bool OpensWithWinKey { get; set; }
}
