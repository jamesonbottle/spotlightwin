using System.ComponentModel;
using System.Diagnostics;
using System.Security;
using Microsoft.Win32;
using Spotlight.Contracts;
using Spotlight.Core;

namespace Spotlight.Indexer;

/// <summary>Removes what the programs stored, for every user, as the uninstaller asks.</summary>
internal static class DataRemoval
{
    private const string ProfilesKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";
    private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(5);

    /// <returns>Zero even when something stays, so that it never stops an uninstall.</returns>
    public static int Run()
    {
        // A running program would write its files again.
        Attempt(() => Stop(Protocol.AppFileName));
        Attempt(() => Stop(Protocol.IndexerFileName));
        Attempt(RemoveIndex);
        Attempt(RemoveUserData);
        return 0;
    }

    private static void Attempt(Action remove)
    {
        try
        {
            remove();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or Win32Exception or InvalidOperationException or SecurityException)
        {
            // The rest still has to go.
        }
    }

    // Only the installed copy: another one elsewhere keeps running.
    private static void Stop(string fileName)
    {
        var installed = Path.Combine(AppContext.BaseDirectory, fileName);
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(fileName)))
        {
            using (process)
            {
                Attempt(() =>
                {
                    if (process.Id != Environment.ProcessId
                        && string.Equals(process.MainModule?.FileName, installed, StringComparison.OrdinalIgnoreCase))
                    {
                        process.Kill();
                        process.WaitForExit(ExitTimeout);
                    }
                });
            }
        }
    }

    private static void RemoveIndex()
    {
        // A folder that someone else owns was never used, and is not this program's to remove.
        var folder = SecureFolder.DefaultPath;
        if (Directory.Exists(folder) && SecureFolder.Ensure(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static void RemoveUserData()
    {
        using var profiles = Registry.LocalMachine.OpenSubKey(ProfilesKey);
        foreach (var sid in profiles?.GetSubKeyNames() ?? [])
        {
            Attempt(() =>
            {
                using var profile = profiles!.OpenSubKey(sid);
                if (profile?.GetValue("ProfileImagePath") is string home)
                {
                    RemoveFiles(Path.Combine(home, "AppData", "Local", UserData.FolderName));
                }
            });

            // Only the hives of signed-in users are loaded.
            Attempt(() => RemoveSignInStart(sid));
        }
    }

    private static void RemoveFiles(string folder)
    {
        foreach (var file in UserData.Files)
        {
            SafeDelete.TryDelete(Path.Combine(folder, file));
        }

        // Stays when anything else was put into it.
        SafeDelete.TryDelete(folder);
    }

    private static void RemoveSignInStart(string sid)
    {
        using var run = Registry.Users.OpenSubKey($@"{sid}\{UserData.RunKey}", writable: true);
        var program = Path.Combine(AppContext.BaseDirectory, Protocol.AppFileName);
        if (run?.GetValue(UserData.RunValue) is string command && UserData.Starts(command, program))
        {
            run.DeleteValue(UserData.RunValue, throwOnMissingValue: false);
        }
    }
}
