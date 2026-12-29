using System.ComponentModel;
using System.Runtime.InteropServices;
using Spotlight.App.Apps;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Launching;

/// <summary>Opens a result through Explorer, or directly when no Explorer shell runs.</summary>
internal sealed class ShellOpenAction : IResultAction
{
    public bool CanExecute(SearchItem item) => !item.IsNotice;

    public async ValueTask ExecuteAsync(SearchItem item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var target = AppsFolder.ParsingName(item);
        // Explorer reports nothing back, so a path that is gone is caught here.
        if (item.Path.Length > 0 && !File.Exists(item.Path) && !Directory.Exists(item.Path))
        {
            throw new Win32Exception((int)WIN32_ERROR.ERROR_FILE_NOT_FOUND);
        }

        await StaTask.Run(() => ExplorerShell.TryOpen(target) || Open(target));
    }

    private static unsafe bool Open(string target)
    {
        fixed (char* file = target)
        {
            var request = new SHELLEXECUTEINFOW
            {
                cbSize = (uint)sizeof(SHELLEXECUTEINFOW),
                fMask = PInvoke.SEE_MASK_FLAG_NO_UI,
                lpFile = new PCWSTR(file),
                nShow = (int)SHOW_WINDOW_CMD.SW_SHOWNORMAL,
            };
            return PInvoke.ShellExecuteEx(ref request)
                ? true
                : throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }
}
