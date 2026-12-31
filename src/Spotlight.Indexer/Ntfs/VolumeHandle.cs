using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.System.Ioctl;

namespace Spotlight.Indexer.Ntfs;

/// <summary>An open NTFS volume. Needs an elevated process.</summary>
public sealed class VolumeHandle : IDisposable
{
    private const int JournalNotActive = 1179;
    private const ulong JournalMaximumSize = 32 * 1024 * 1024;
    private const ulong JournalAllocationDelta = 8 * 1024 * 1024;

    private readonly SafeFileHandle _handle;

    private VolumeHandle(SafeFileHandle handle) => _handle = handle;

    public static VolumeHandle Open(string root)
    {
        ArgumentNullException.ThrowIfNull(root);

        // The device form of "C:\" is "\\.\C:".
        var handle = PInvoke.CreateFile(
            @"\\.\" + root.TrimEnd('\\'),
            (uint)(GENERIC_ACCESS_RIGHTS.GENERIC_READ | GENERIC_ACCESS_RIGHTS.GENERIC_WRITE),
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            default,
            null);
        if (handle.IsInvalid)
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw new Win32Exception(error);
        }

        return new VolumeHandle(handle);
    }

    /// <summary>The journal's state; the journal is created when the volume has none.</summary>
    public unsafe JournalState QueryJournal()
    {
        USN_JOURNAL_DATA_V0 data = default;
        var error = TryControl(PInvoke.FSCTL_QUERY_USN_JOURNAL, null, 0, &data, sizeof(USN_JOURNAL_DATA_V0), out _);
        if (error == JournalNotActive)
        {
            var create = new CREATE_USN_JOURNAL_DATA
            {
                MaximumSize = JournalMaximumSize,
                AllocationDelta = JournalAllocationDelta,
            };
            Check(TryControl(
                PInvoke.FSCTL_CREATE_USN_JOURNAL, &create, sizeof(CREATE_USN_JOURNAL_DATA), null, 0, out _));
            error = TryControl(
                PInvoke.FSCTL_QUERY_USN_JOURNAL, null, 0, &data, sizeof(USN_JOURNAL_DATA_V0), out _);
        }

        Check(error);
        return new JournalState(data.UsnJournalID, data.FirstUsn, data.NextUsn);
    }

    /// <summary>Sends one control code and returns the Win32 error, or zero.</summary>
    internal unsafe int TryControl(uint code, void* input, int inputSize, void* output, int outputSize, out int returned)
    {
        var added = false;
        try
        {
            _handle.DangerousAddRef(ref added);
            uint bytes = 0;
            var ok = PInvoke.DeviceIoControl(
                (HANDLE)_handle.DangerousGetHandle(),
                code,
                input,
                (uint)inputSize,
                output,
                (uint)outputSize,
                &bytes,
                null);
            returned = (int)bytes;
            return ok ? 0 : Marshal.GetLastPInvokeError();
        }
        finally
        {
            if (added)
            {
                _handle.DangerousRelease();
            }
        }
    }

    public void Dispose() => _handle.Dispose();

    private static void Check(int error)
    {
        if (error != 0)
        {
            throw new Win32Exception(error);
        }
    }
}
