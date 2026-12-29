using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Search;

/// <summary>The elevated indexer, started through UAC.</summary>
internal sealed class IndexerProcess : IDisposable
{
    private const string FileName = "Spotlight.Indexer.exe";

    private readonly SafeProcessHandle _handle;

    private IndexerProcess(SafeProcessHandle handle) => _handle = handle;

    public unsafe uint Id
    {
        get
        {
            var added = false;
            try
            {
                _handle.DangerousAddRef(ref added);
                return PInvoke.GetProcessId((HANDLE)_handle.DangerousGetHandle());
            }
            finally
            {
                if (added)
                {
                    _handle.DangerousRelease();
                }
            }
        }
    }

    /// <returns>Null when the user declines the UAC prompt.</returns>
    public static unsafe IndexerProcess? Start(string pipeName, string userSid)
    {
        var path = Path.Combine(AppContext.BaseDirectory, FileName);
        var arguments = string.Create(
            CultureInfo.InvariantCulture, $"{pipeName} {userSid} {Environment.ProcessId}");
        fixed (char* verb = "runas")
        fixed (char* file = path)
        fixed (char* parameters = arguments)
        {
            var request = new SHELLEXECUTEINFOW
            {
                cbSize = (uint)sizeof(SHELLEXECUTEINFOW),
                fMask = PInvoke.SEE_MASK_FLAG_NO_UI | PInvoke.SEE_MASK_NOCLOSEPROCESS,
                lpVerb = new PCWSTR(verb),
                lpFile = new PCWSTR(file),
                lpParameters = new PCWSTR(parameters),
                nShow = (int)SHOW_WINDOW_CMD.SW_HIDE,
            };
            if (PInvoke.ShellExecuteEx(ref request))
            {
                return new IndexerProcess(new SafeProcessHandle(request.hProcess, ownsHandle: true));
            }

            var error = Marshal.GetLastPInvokeError();
            return error == (int)WIN32_ERROR.ERROR_CANCELLED ? null : throw new Win32Exception(error);
        }
    }

    public void Dispose() => _handle.Dispose();
}
