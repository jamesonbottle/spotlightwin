using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace Spotlight.App.Apps;

/// <summary>Folders that only the shell knows the place of.</summary>
internal static class KnownFolders
{
    /// <returns>The folder's path, or empty when there is none.</returns>
    public static string PathOf(in Guid folder)
    {
        var found = PInvoke.SHGetKnownFolderPath(folder, KNOWN_FOLDER_FLAG.KF_FLAG_DEFAULT, default, out var path);
        using (path)
        {
            return found.Succeeded ? Marshal.PtrToStringUni(path.DangerousGetHandle()) ?? string.Empty : string.Empty;
        }
    }
}
