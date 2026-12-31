using System.ComponentModel;
using System.Runtime.InteropServices;
using Spotlight.Core;
using Spotlight.Core.Models;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.Shell.Common;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Apps;

/// <summary>
/// The tasks Windows lists for the Control Panel, such as "Create and format hard disk partitions".
/// Used off the UI thread.
/// </summary>
internal static class ControlPanelTasks
{
    // The shell's "All Tasks" folder.
    private const string Folder = "shell:::{ED7BA470-8E54-465E-825C-99712043E01C}";

    /// <returns>Empty when the shell cannot list them.</returns>
    public static IReadOnlyList<SearchItem> Read()
    {
        try
        {
            return ShellLinks.Tasks(Items().Select(item => (
                NameOf(item, SIGDN.SIGDN_NORMALDISPLAY),
                NameOf(item, SIGDN.SIGDN_DESKTOPABSOLUTEPARSING))));
        }
        catch (Exception exception) when (exception is COMException or IOException or ArgumentException)
        {
            return [];
        }
    }

    /// <summary>Found by listing the folder again: the name is not relied on to parse back into the item.</summary>
    public static IShellItem? Find(string shellName) =>
        Items().FirstOrDefault(item => NameOf(item, SIGDN.SIGDN_DESKTOPABSOLUTEPARSING)
            .Equals(shellName, StringComparison.OrdinalIgnoreCase));

    /// <summary>The task's icon source. Parsing the name is tried first: listing the folder costs more.</summary>
    public static IShellItemImageFactory? IconOf(string shellName) =>
        PInvoke.SHCreateItemFromParsingName<IShellItemImageFactory>(shellName, null, out var factory).Succeeded
            ? factory
            : Find(shellName) as IShellItemImageFactory;

    /// <summary>Runs the task, as a double click on it in its folder would.</summary>
    /// <exception cref="Win32Exception">The task is gone or could not be started.</exception>
    public static unsafe bool Open(string shellName)
    {
        ITEMIDLIST* id = null;
        try
        {
            var item = Find(shellName)
                ?? throw new Win32Exception((int)WIN32_ERROR.ERROR_FILE_NOT_FOUND);
            PInvoke.SHGetIDListFromObject(item, &id).ThrowOnFailure();

            var info = new SHELLEXECUTEINFOW
            {
                cbSize = (uint)sizeof(SHELLEXECUTEINFOW),
                fMask = PInvoke.SEE_MASK_INVOKEIDLIST | PInvoke.SEE_MASK_FLAG_NO_UI,
                lpIDList = id,
                nShow = (int)SHOW_WINDOW_CMD.SW_SHOWNORMAL,
            };
            return PInvoke.ShellExecuteEx(ref info)
                ? true
                : throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
        catch (Exception exception) when (exception is COMException or IOException or ArgumentException)
        {
            throw new Win32Exception(exception.HResult);
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)id);
        }
    }

    private static unsafe List<IShellItem> Items()
    {
        PInvoke.SHCreateItemFromParsingName<IShellItem>(Folder, null, out var folder).ThrowOnFailure();
        folder.BindToHandler<IEnumShellItems>(null, PInvoke.BHID_EnumItems, out var items);

        var found = new List<IShellItem>();
        var batch = new IShellItem[1];
        while (true)
        {
            uint fetched = 0;
            items.Next(1, batch, &fetched);
            if (fetched == 0)
            {
                return found;
            }

            found.Add(batch[0]);
        }
    }

    private static unsafe string NameOf(IShellItem item, SIGDN kind)
    {
        item.GetDisplayName(kind, out var name);
        try
        {
            return name.ToString();
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)name.Value);
        }
    }
}
