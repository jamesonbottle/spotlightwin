using Spotlight.Indexer.Ipc;

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
var hits = await LoopbackCheck.SearchAsync("probe", timeout.Token);
return hits is [{ Name: "probe" }] ? 0 : 1;
