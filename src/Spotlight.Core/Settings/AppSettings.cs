namespace Spotlight.Core.Settings;

/// <summary>What the user can choose. A setting that was never stored keeps the value set here.</summary>
public sealed class AppSettings
{
    // Settable, not init: the JSON source generator would replace a missing init property with false.
    public bool AppsOnly { get; set; } = true;

    /// <summary>Apps come from the taskbar pins, desktops and Start menu, not the full installed list.</summary>
    public bool UserAppsOnly { get; set; }
}
