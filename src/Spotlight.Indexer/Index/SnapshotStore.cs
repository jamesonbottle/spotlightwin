using System.Globalization;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Spotlight.Indexer.Index;

/// <summary>
/// Snapshot files in a folder only administrators can open. Anything another user
/// could have put there is ignored, as this process is elevated.
/// </summary>
public sealed class SnapshotStore(string folder)
{
    private const int BufferSize = 1024 * 1024;

    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier System = new(WellKnownSidType.LocalSystemSid, null);

    public static SnapshotStore CreateDefault() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Spotlight"));

    public (SnapshotHeader Header, RecordStore Records)? Load(uint serial)
    {
        try
        {
            var file = new FileInfo(PathFor(serial));
            if (!FolderIsSafe() || !file.Exists || !IsTrusted(file.GetAccessControl(AccessControlSections.Owner)))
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
            if (!FolderIsSafe())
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

            var security = new FileSecurity();
            security.SetOwner(Administrators);
            temporary.SetAccessControl(security);
            File.Move(temporary.FullName, path, overwrite: true);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool IsTrusted(FileSystemSecurity security)
    {
        var owner = security.GetOwner(typeof(SecurityIdentifier));
        return Administrators.Equals(owner) || System.Equals(owner);
    }

    private static DirectorySecurity AdministratorsOnly()
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.SetOwner(Administrators);
        foreach (var account in (SecurityIdentifier[])[Administrators, System])
        {
            security.AddAccessRule(new FileSystemAccessRule(
                account,
                FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));
        }

        return security;
    }

    private bool FolderIsSafe()
    {
        var directory = new DirectoryInfo(folder);
        if (!directory.Exists)
        {
            directory.Create(AdministratorsOnly());
            directory.Refresh();
        }

        // A link could lead anywhere, and another owner could change the rules back.
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0
            || !IsTrusted(directory.GetAccessControl(AccessControlSections.Owner)))
        {
            return false;
        }

        directory.SetAccessControl(AdministratorsOnly());
        return true;
    }

    private string PathFor(uint serial) =>
        Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{serial:X8}.idx"));
}
