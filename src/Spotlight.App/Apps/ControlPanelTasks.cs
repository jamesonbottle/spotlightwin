using System.Collections.Concurrent;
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

    // Each task's item ID, taken while listing: finding a task again would list the whole folder.
    private static readonly ConcurrentDictionary<string, byte[]> Ids = new(StringComparer.OrdinalIgnoreCase);

    /// <returns>Empty when the shell cannot list them.</returns>
    public static IReadOnlyList<SearchItem> Read()
    {
        try
        {
            var tasks = new List<(string Name, string ShellName)>();
            foreach (var item in Items())
            {
                var shellName = NameOf(item, SIGDN.SIGDN_DESKTOPABSOLUTEPARSING);
                Ids[shellName] = IdOf(item);
                tasks.Add((NameOf(item, SIGDN.SIGDN_NORMALDISPLAY), shellName));
            }

            return ShellLinks.Tasks(tasks);
        }
        catch (Exception exception) when (exception is COMException or IOException or ArgumentException)
        {
            return [];
        }
    }

    /// <summary>The task's icon source, or null when the task is gone.</summary>
    public static unsafe IShellItemImageFactory? IconOf(string shellName)
    {
        if (Find(shellName) is not { } id)
        {
            return null;
        }

        fixed (byte* pointer = id)
        {
            PInvoke.SHCreateItemFromIDList<IShellItemImageFactory>(in *(ITEMIDLIST*)pointer, out var factory)
                .ThrowOnFailure();
            return factory;
        }
    }

    /// <summary>Runs the task, as a double click on it in its folder would.</summary>
    /// <exception cref="Win32Exception">The task is gone or could not be started.</exception>
    public static unsafe bool Open(string shellName)
    {
        try
        {
            var id = Find(shellName)
                ?? throw new Win32Exception((int)WIN32_ERROR.ERROR_FILE_NOT_FOUND);
            fixed (byte* pointer = id)
            {
                var info = new SHELLEXECUTEINFOW
                {
                    cbSize = (uint)sizeof(SHELLEXECUTEINFOW),
                    // The calling thread ends at once, so the launch must finish before the call returns.
                    fMask = PInvoke.SEE_MASK_INVOKEIDLIST | PInvoke.SEE_MASK_FLAG_NO_UI | PInvoke.SEE_MASK_NOASYNC,
                    lpIDList = pointer,
                    nShow = (int)SHOW_WINDOW_CMD.SW_SHOWNORMAL,
                };
                return PInvoke.ShellExecuteEx(ref info)
                    ? true
                    : throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
        }
        catch (Exception exception) when (exception is COMException or IOException or ArgumentException)
        {
            throw new Win32Exception(exception.HResult);
        }
    }

    // Listed again only for a task not seen yet.
    private static byte[]? Find(string shellName)
    {
        if (!Ids.ContainsKey(shellName))
        {
            _ = Read();
        }

        return Ids.GetValueOrDefault(shellName);
    }

    private static unsafe byte[] IdOf(IShellItem item)
    {
        ITEMIDLIST* id = null;
        try
        {
            PInvoke.SHGetIDListFromObject(item, &id).ThrowOnFailure();
            return new ReadOnlySpan<byte>(id, checked((int)PInvoke.ILGetSize(id))).ToArray();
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
