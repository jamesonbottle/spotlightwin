using System.Security.Principal;
using Spotlight.Contracts;
using Spotlight.Indexer;

// The arguments choose a mode and nothing else: no caller decides what this elevated process opens.
switch (args)
{
    case ["--scan"]:
        return ScanReport.Run(Console.Out, CancellationToken.None);
    case [Protocol.RegisterArgument]:
        return TaskRegistration.Run();
    case [Protocol.UnregisterArgument]:
        return TaskRegistration.Remove();
    case [Protocol.PurgeArgument]:
        return DataRemoval.Run(SecureFolder.DefaultPath);
    case [Protocol.ServeArgument]:
        using (var identity = WindowsIdentity.GetCurrent())
        {
            return await IndexerHost.RunAsync(identity.User!);
        }

    default:
        return 2;
}
