using System.Globalization;
using System.Security.Principal;
using Spotlight.Contracts;
using Spotlight.Indexer;

if (args is ["--scan"])
{
    return ScanReport.Run(Console.Out, CancellationToken.None);
}

// Only the app starts this program; anything else is refused.
if (args is [var pipeName, var sid, var processId]
    && pipeName.StartsWith(Protocol.PipeNamePrefix, StringComparison.Ordinal)
    && sid.StartsWith("S-1-", StringComparison.Ordinal)
    && int.TryParse(processId, NumberStyles.None, CultureInfo.InvariantCulture, out var appProcessId))
{
    return await IndexerHost.RunAsync(pipeName, new SecurityIdentifier(sid), appProcessId);
}

return 2;
