using System.Runtime.InteropServices;
using Spotlight.Core;
using Spotlight.Core.Models;
using Spotlight.Core.Options;
using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace Spotlight.App.Apps;

/// <summary>Taskbar pins, Start menu, desktop and Quick Launch entries.</summary>
internal static class ShortcutFolders
{
    public static IReadOnlyList<SearchItem> Read(ShortcutOptions options)
    {
        (string Path, bool Deep)[] folders =
        [
            (Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), true),
            (Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), true),
            (Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), false),
            (Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), false),
            // Taskbar pins are kept below it.
            (QuickLaunch(), true),
        ];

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
                if (IsListed(path, name, options))
                {
                    found.TryAdd(
                        Path.GetFileNameWithoutExtension(name),
                        new SearchItem(path, name, Category.LooseExecutable, path));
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

    private static string QuickLaunch()
    {
        var found = PInvoke.SHGetKnownFolderPath(
            PInvoke.FOLDERID_QuickLaunch, KNOWN_FOLDER_FLAG.KF_FLAG_DEFAULT, default, out var path);
        using (path)
        {
            return found.Succeeded ? Marshal.PtrToStringUni(path.DangerousGetHandle()) ?? string.Empty : string.Empty;
        }
    }
}
