using System.ComponentModel;
using System.Runtime.InteropServices;
using Spotlight.Core;
using Spotlight.Core.Abstractions;
using Spotlight.Core.Models;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell.Common;

namespace Spotlight.App.Launching;

/// <summary>Opens the folder a file is in, with the file selected.</summary>
internal sealed class OpenLocationAction : IResultAction
{
    public ActionKind Kind => ActionKind.OpenLocation;

    public bool CanExecute(SearchItem item) => FileLocation.Offers(item);

    public async ValueTask ExecuteAsync(SearchItem item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(item.Path))
        {
            throw new Win32Exception((int)WIN32_ERROR.ERROR_FILE_NOT_FOUND);
        }

        // Lets the folder window come to the front; only the foreground process can.
        PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
        var opened = await StaTask.Run(() => Select(item.Path));
        if (!opened)
        {
            throw new Win32Exception((int)WIN32_ERROR.ERROR_FILE_NOT_FOUND);
        }
    }

    private static unsafe bool Select(string path)
    {
        ITEMIDLIST* file = null;
        try
        {
            fixed (char* name = path)
            {
                if (PInvoke.SHParseDisplayName(new PCWSTR(name), null, &file, 0, null).Failed)
                {
                    return false;
                }
            }

            // With no items listed, the one given is selected in its parent folder.
            return PInvoke.SHOpenFolderAndSelectItems(file, 0, null, 0).Succeeded;
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)file);
        }
    }
}
