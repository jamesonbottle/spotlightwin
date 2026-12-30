using System.Diagnostics;
using Spotlight.Contracts;
using Spotlight.Core;

namespace Spotlight.App.Search;

/// <summary>
/// Starts the indexer. Below Program Files it has a scheduled task, registered through one UAC
/// prompt; a packaged one, and one anywhere a user could replace it, asks every time.
/// </summary>
internal static class IndexerStart
{
    /// <returns>False when the user declines the UAC prompt.</returns>
    public static bool Start(string userSid, TimeSpan registerTimeout)
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!IndexerTask.CanRun(IndexerProcess.Path, programFiles))
        {
            return IndexerProcess.Elevate(Protocol.ServeArgument);
        }

        var name = Protocol.TaskName(userSid);
        var (found, definition) = Schedule("/query", "/tn", name, "/xml");

        // An update installs to another folder, which the old task does not name.
        var current = found && string.Equals(
            IndexerTask.CommandOf(definition), IndexerProcess.Path, StringComparison.OrdinalIgnoreCase);
        if (current && Schedule("/run", "/tn", name).Succeeded)
        {
            return true;
        }

        if (!IndexerProcess.Elevate(Protocol.RegisterArgument, registerTimeout))
        {
            return false;
        }

        return Schedule("/run", "/tn", name).Succeeded
            ? true
            : throw new IOException("The indexer task did not start.");
    }

    private static (bool Succeeded, string Output) Schedule(params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"))
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode == 0, output);
    }
}
