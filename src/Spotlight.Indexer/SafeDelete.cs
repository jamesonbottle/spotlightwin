using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

namespace Spotlight.Indexer;

/// <summary>
/// Deletes below folders a user can change, from a process with more rights than that user. A link
/// planted on the way must not lead the deletion elsewhere.
/// </summary>
public static class SafeDelete
{
    // The longest path Windows allows, prefix included.
    private const int PathCapacity = 32767;

    private const string FinalPathPrefix = @"\\?\";

    /// <summary>Removes a file or an empty folder that really is at this path.</summary>
    /// <param name="path">A full path on a local drive, in its long form.</param>
    /// <returns>False when nothing was removed.</returns>
    public static unsafe bool TryDelete(string path)
    {
        // Opens a link itself, not its target; a link higher up shows in the final path.
        using var handle = PInvoke.CreateFile(
            path,
            (uint)FILE_ACCESS_RIGHTS.DELETE,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE | FILE_SHARE_MODE.FILE_SHARE_DELETE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_OPEN_REPARSE_POINT
                | FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_BACKUP_SEMANTICS,
            null);
        if (handle.IsInvalid)
        {
            return false;
        }

        var file = (HANDLE)handle.DangerousGetHandle();
        var buffer = new char[PathCapacity];
        fixed (char* final = buffer)
        {
            var length = PInvoke.GetFinalPathNameByHandle(file, new PWSTR(final), PathCapacity, default);
            if (length == 0 || length >= PathCapacity
                || !buffer.AsSpan(0, (int)length).Equals(FinalPathPrefix + path, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        // Marks the very object just checked, which goes when the handle closes.
        byte delete = 1;
        return PInvoke.SetFileInformationByHandle(
            file, FILE_INFO_BY_HANDLE_CLASS.FileDispositionInfo, &delete, sizeof(byte));
    }
}
