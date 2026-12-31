using System.Diagnostics;
using Spotlight.Core;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Windows.Win32;

namespace Spotlight.App.Apps;

/// <summary>Taskbar pins, Start menu, desktop and Quick Launch entries.</summary>
internal static class ShortcutFolders
{
    private const string PinsFolder = "User Pinned";
    private const string TaskbarFolder = "TaskBar";

    /// <summary>Program shortcuts listed with the installed apps while only apps are searched.</summary>
    public static IReadOnlyList<SearchItem> Read(ShortcutOptions options) =>
        // Taskbar pins are kept below Quick Launch.
        Read(options, [.. StartAndDesktop(), (QuickLaunch(), true)]);

    /// <summary>What the user keeps at hand, listed as the apps themselves.</summary>
    public static IReadOnlyList<SearchItem> ReadUserApps(ShortcutOptions options)
    {
        var pins = Path.Combine(QuickLaunch(), PinsFolder, TaskbarFolder);
        string[] menus =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
        ];
        return Read(
            options,
            [.. StartAndDesktop(), (pins, false)],
            path => menus.Any(menu => ProgramShortcuts.IsInFolder(path, menu, options.ExcludedUserAppFolders)));
    }

    private static (string Path, bool Deep)[] StartAndDesktop() =>
    [
        (Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), true),
        (Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), true),
        (Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), false),
        (Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), false),
    ];

    private static List<SearchItem> Read(
        ShortcutOptions options, (string Path, bool Deep)[] folders, Func<string, bool>? excluded = null)
    {
        // The same program is often in several of these; the first one stands for all.
        var found = new Dictionary<string, SearchItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var (folder, deep) in folders)
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            var enumeration = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = deep };
            foreach (var path in Directory.EnumerateFiles(folder, "*", enumeration))
            {
                var name = Path.GetFileName(path);
                if (excluded?.Invoke(path) != true
                    && IsListed(path, name, options)
                    && ProgramShortcuts.TitleOf(path, () => DescriptionOf(path)) is { } title)
                {
                    found.TryAdd(title, ProgramShortcuts.AsApp(path, title));
                }
            }
        }

        return new List<SearchItem>(found.Values);
    }

    private static bool IsListed(string path, string name, ShortcutOptions options)
    {
        try
        {
            return ProgramShortcuts.IsListed(name, () => File.ReadLines(path), options);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string? DescriptionOf(string path)
    {
        try
        {
            return FileVersionInfo.GetVersionInfo(path).FileDescription;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string QuickLaunch() => KnownFolders.PathOf(PInvoke.FOLDERID_QuickLaunch);
}
