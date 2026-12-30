using System.Globalization;
using System.Security.AccessControl;

namespace Spotlight.Indexer.Index;

/// <summary>
/// Snapshot files in a folder only administrators can open. Anything another user
/// could have put there is ignored, as this process is elevated.
/// </summary>
public sealed class SnapshotStore(string folder)
{
    private const int BufferSize = 1024 * 1024;

    public static SnapshotStore CreateDefault() => new(SecureFolder.DefaultPath);

    public (SnapshotHeader Header, RecordStore Records)? Load(uint serial)
    {
        try
        {
            var file = new FileInfo(PathFor(serial));
            if (!SecureFolder.Ensure(folder) || !file.Exists
                || !SecureFolder.IsTrusted(file.GetAccessControl(AccessControlSections.Owner)))
            {
                return null;
            }

            using var stream = new FileStream(
                file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize);
            var loaded = Snapshot.Read(stream);
            return loaded?.Header.Serial == serial ? loaded : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Replaces the file in one step, so a crash leaves the old or the new one.</summary>
    /// <returns>False when nothing was saved; the next start then scans.</returns>
    public bool Save(in SnapshotHeader header, RecordStore records)
    {
        try
        {
            if (!SecureFolder.Ensure(folder))
            {
                return false;
            }

            var path = PathFor(header.Serial);
            var temporary = new FileInfo(path + ".tmp");
            using (var stream = new FileStream(
                temporary.FullName, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize))
            {
                Snapshot.Write(stream, header, records);
            }

            SecureFolder.GiveToAdministrators(temporary);
            File.Move(temporary.FullName, path, overwrite: true);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or InvalidOperationException)
        {
            return false;
        }
    }

    private string PathFor(uint serial) =>
        Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{serial:X8}.idx"));
}
