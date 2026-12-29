using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace Spotlight.App.Apps;

/// <summary>The shell's list of installed programs, Win32 and Store alike.</summary>
internal static class AppsFolder
{
    public static int Count()
    {
        PInvoke.SHGetKnownFolderItem(
            PInvoke.FOLDERID_AppsFolder,
            KNOWN_FOLDER_FLAG.KF_FLAG_DEFAULT,
            null,
            typeof(IShellItem).GUID,
            out var folder).ThrowOnFailure();

        ((IShellItem)folder).BindToHandler(
            null, PInvoke.BHID_EnumItems, typeof(IEnumShellItems).GUID, out var items);

        var enumerator = (IEnumShellItems)items;
        var batch = new IShellItem[1];
        var count = 0;
        uint fetched = 0;
        while (true)
        {
            enumerator.Next(1, batch, out fetched);
            if (fetched == 0)
            {
                return count;
            }

            count++;
        }
    }
}
