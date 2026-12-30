namespace Spotlight.Core.Options;

/// <summary>What counts as a program in the shortcut folders, listed when only apps are searched.</summary>
public sealed class ShortcutOptions
{
    public IReadOnlyList<string> Extensions { get; set; } = [".exe", ".lnk", ".appref-ms"];

    /// <summary>A <c>.url</c> file is listed only when it starts a game launcher.</summary>
    public IReadOnlyList<string> LauncherSchemes { get; set; } =
        ["steam:", "com.epicgames.launcher:", "uplay:", "origin2:", "battlenet:"];

    /// <summary>
    /// Folders of the all-users Start menu left out of the user's apps. Some have one name on disk and
    /// another in the menu, so both are here.
    /// </summary>
    public IReadOnlyList<string> ExcludedUserAppFolders { get; set; } =
    [
        "Accessibility", "Maintenance", "Accessories", "Windows Accessories", "Windows PowerShell",
        "System Tools", "Windows System", "Administrative Tools", "Windows Tools",
    ];
}
