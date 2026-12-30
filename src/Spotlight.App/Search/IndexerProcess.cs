using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Search;

/// <summary>Starting the indexer through UAC, and telling whether a process runs it.</summary>
internal static class IndexerProcess
{
    private const int PathCapacity = 32768;

    public static string Path { get; } = System.IO.Path.Combine(AppContext.BaseDirectory, "Spotlight.Indexer.exe");

    /// <param name="exitTimeout">When given, waits that long for the program to succeed.</param>
    /// <returns>False when the user declines the UAC prompt.</returns>
    public static unsafe bool Elevate(string argument, TimeSpan? exitTimeout = null)
    {
        fixed (char* verb = "runas")
        fixed (char* file = Path)
        fixed (char* parameters = argument)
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
            if (!PInvoke.ShellExecuteEx(ref request))
            {
                var error = Marshal.GetLastPInvokeError();
                return error == (int)WIN32_ERROR.ERROR_CANCELLED ? false : throw new Win32Exception(error);
            }

            using var process = new SafeProcessHandle(request.hProcess, ownsHandle: true);
            if (exitTimeout is { } timeout)
            {
                if (PInvoke.WaitForSingleObject(process, (uint)timeout.TotalMilliseconds) != WAIT_EVENT.WAIT_OBJECT_0
                    || !PInvoke.GetExitCodeProcess(process, out var exitCode)
                    || exitCode != 0)
                {
                    throw new IOException("The indexer did not register its task.");
                }
            }

            return true;
        }
    }

    public static unsafe bool IsRunBy(uint processId)
    {
        using var process = new SafeProcessHandle(
            PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId),
            ownsHandle: true);
        if (process.IsInvalid)
        {
            return false;
        }

        var path = new char[PathCapacity];
        var length = (uint)path.Length;
        var added = false;
        try
        {
            process.DangerousAddRef(ref added);
            fixed (char* buffer = path)
            {
                return PInvoke.QueryFullProcessImageName(
                        (HANDLE)process.DangerousGetHandle(),
                        PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32,
                        new PWSTR(buffer),
                        &length)
                    && path.AsSpan(0, (int)length).Equals(Path, StringComparison.OrdinalIgnoreCase);
            }
        }
        finally
        {
            if (added)
            {
                process.DangerousRelease();
            }
        }
    }
}
