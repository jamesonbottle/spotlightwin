using System.Runtime.InteropServices;
using Spotlight.Core.Models;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace Spotlight.App.Apps;

/// <summary>The shell's list of installed programs, Win32 and Store alike.</summary>
internal static class AppsFolder
{
    private const string Prefix = @"shell:AppsFolder\";

    /// <summary>The name the shell knows an item by.</summary>
    public static string ParsingName(SearchItem item) =>
        item.Category == Category.App ? Prefix + item.Id : item.Path;

    public static unsafe IReadOnlyList<SearchItem> Read()
    {
        PInvoke.SHGetKnownFolderItem<IShellItem>(
            PInvoke.FOLDERID_AppsFolder, KNOWN_FOLDER_FLAG.KF_FLAG_DEFAULT, default, out var folder)
            .ThrowOnFailure();
        folder.BindToHandler<IEnumShellItems>(null, PInvoke.BHID_EnumItems, out var items);

        var apps = new List<SearchItem>();
        var batch = new IShellItem[1];
        while (true)
        {
            uint fetched = 0;
            items.Next(1, batch, &fetched);
            if (fetched == 0)
            {
                return apps;
            }

            var item = batch[0];
            item.GetDisplayName(SIGDN.SIGDN_NORMALDISPLAY, out var name);
            item.GetDisplayName(SIGDN.SIGDN_PARENTRELATIVEPARSING, out var id);
            apps.Add(new SearchItem(Take(id), Take(name), Category.App, TargetPath: TargetOf(item)));
        }
    }

    private static unsafe string Take(PWSTR text)
    {
        try
        {
            return text.ToString();
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)text.Value);
        }
    }

    /// <summary>The executable behind the entry; Store apps have none.</summary>
    private static string? TargetOf(IShellItem item)
    {
        if (item is not IShellItem2 detailed)
        {
            return null;
        }

        try
        {
            detailed.GetString(PInvoke.PKEY_Link_TargetParsingPath, out var target);
            return Take(target);
        }
        catch (Exception exception) when (exception is COMException or ArgumentException or FileNotFoundException)
        {
            return null;
        }
    }
}
