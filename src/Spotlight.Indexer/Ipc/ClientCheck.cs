using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;

namespace Spotlight.Indexer.Ipc;

/// <summary>
/// Whether the process on the other end of the pipe runs the expected program.
/// A filter against accidents, not a security boundary.
/// </summary>
internal static class ClientCheck
{
    private const int PathCapacity = 32768;

    public static unsafe bool IsProgram(SafePipeHandle pipe, string expectedPath)
    {
        var added = false;
        try
        {
            pipe.DangerousAddRef(ref added);
            uint processId = 0;
            if (!PInvoke.GetNamedPipeClientProcessId((HANDLE)pipe.DangerousGetHandle(), &processId))
            {
                return false;
            }

            using var process = new SafeProcessHandle(
                PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId),
                ownsHandle: true);
            if (process.IsInvalid)
            {
                return false;
            }

            var path = new char[PathCapacity];
            var length = (uint)path.Length;
            fixed (char* buffer = path)
            {
                return PInvoke.QueryFullProcessImageName(
                        (HANDLE)process.DangerousGetHandle(),
                        PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32,
                        new PWSTR(buffer),
                        &length)
                    && path.AsSpan(0, (int)length).Equals(expectedPath, StringComparison.OrdinalIgnoreCase);
            }
        }
        finally
        {
            if (added)
            {
                pipe.DangerousRelease();
            }
        }
    }
}
