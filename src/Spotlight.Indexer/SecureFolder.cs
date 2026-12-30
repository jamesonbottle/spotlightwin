using System.Security.AccessControl;
using System.Security.Principal;
using Spotlight.Core;

namespace Spotlight.Indexer;

/// <summary>
/// A folder only administrators can open. Anything another user could have put there
/// must be ignored, as this process is elevated.
/// </summary>
internal static class SecureFolder
{
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier System = new(WellKnownSidType.LocalSystemSid, null);

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), UserData.FolderName);

    /// <summary>Creates the folder or restores its rules.</summary>
    /// <returns>False when it cannot be trusted.</returns>
    public static bool Ensure(string folder)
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

    public static bool IsTrusted(FileSystemSecurity security)
    {
        var owner = security.GetOwner(typeof(SecurityIdentifier));
        return Administrators.Equals(owner) || System.Equals(owner);
    }

    public static void GiveToAdministrators(FileInfo file)
    {
        var security = new FileSecurity();
        security.SetOwner(Administrators);
        file.SetAccessControl(security);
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
}
