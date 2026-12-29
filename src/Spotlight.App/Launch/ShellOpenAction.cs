using System.ComponentModel;
using System.Runtime.InteropServices;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Launching;

/// <summary>Opens a result the way Explorer would, without elevation.</summary>
internal sealed class ShellOpenAction : IResultAction
{
    private const string AppsFolderPrefix = @"shell:AppsFolder\";

    public bool CanExecute(SearchItem item) => !item.IsNotice;

    public async ValueTask ExecuteAsync(SearchItem item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var target = item.Category == Category.App ? AppsFolderPrefix + item.Id : item.Path;
        await StaTask.Run(() => Open(target));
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
