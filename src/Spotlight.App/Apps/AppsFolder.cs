using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace Spotlight.App.Apps;

/// <summary>The shell's list of installed programs, Win32 and Store alike.</summary>
internal static class AppsFolder
{
    public static unsafe int Count()
    {
        PInvoke.SHGetKnownFolderItem<IShellItem>(
            PInvoke.FOLDERID_AppsFolder, KNOWN_FOLDER_FLAG.KF_FLAG_DEFAULT, default, out var folder)
            .ThrowOnFailure();
        folder.BindToHandler<IEnumShellItems>(null, PInvoke.BHID_EnumItems, out var items);

        var batch = new IShellItem[1];
        var count = 0;
        while (true)
        {
            uint fetched = 0;
            items.Next(1, batch, &fetched);
            if (fetched == 0)
            {
                return count;
            }

            count++;
        }
    }
}
