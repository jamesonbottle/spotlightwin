using Spotlight.Indexer;
using Spotlight.Indexer.Ipc;

if (args is ["--scan"])
{
    return ScanReport.Run(Console.Out, CancellationToken.None);
}

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
var hits = await LoopbackCheck.SearchAsync("probe", timeout.Token);
return hits is [{ Name: "probe" }] ? 0 : 1;
