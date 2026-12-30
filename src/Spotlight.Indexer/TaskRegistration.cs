using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Xml;
using Spotlight.Contracts;
using Spotlight.Core;

namespace Spotlight.Indexer;

/// <summary>Registers, and removes, the task that starts this program without a prompt.</summary>
internal static class TaskRegistration
{
    public static int Run()
    {
        var program = Environment.ProcessPath!;
        if (!IndexerTask.IsProtected(program, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)))
        {
            return 1;
        }

        try
        {
            string sid;
            using (var identity = WindowsIdentity.GetCurrent())
            {
                sid = identity.User!.Value;
            }

            // The definition waits where no one else can swap it before it is read.
            var folder = SecureFolder.DefaultPath;
            if (!SecureFolder.Ensure(folder))
            {
                return 1;
            }

            var file = Path.Combine(folder, "task.xml");
            using (var writer = XmlWriter.Create(file, new XmlWriterSettings { Encoding = Encoding.Unicode }))
            {
                IndexerTask.Define(sid, program, Protocol.ServeArgument).Save(writer);
            }

            try
            {
                return Create(Protocol.TaskName(sid), file);
            }
            finally
            {
                File.Delete(file);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or Win32Exception or InvalidOperationException)
        {
            return 1;
        }
    }

    /// <returns>Zero even when a task stays, so that it never stops an uninstall.</returns>
    public static int Remove()
    {
        try
        {
            var (_, list) = Schedule("/query", "/fo", "csv", "/nh");
            foreach (var line in list.Split('\n'))
            {
                // Each line starts with the quoted task path.
                var fields = line.Split('"');
                if (fields.Length > 1
                    && fields[1].StartsWith(@"\" + Protocol.TaskNamePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    Schedule("/delete", "/tn", fields[1], "/f");
                }
            }
        }
        catch (Exception exception) when (exception is IOException or Win32Exception or InvalidOperationException)
        {
            // The files still have to go.
        }

        return 0;
    }

    private static int Create(string name, string definition) =>
        Schedule("/create", "/tn", name, "/xml", definition, "/f").ExitCode;

    private static (int ExitCode, string Output) Schedule(params string[] arguments)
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
        return (process.ExitCode, output);
    }
}
