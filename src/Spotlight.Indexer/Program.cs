using Spotlight.Contracts;
using Spotlight.Indexer.Ipc;

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
var version = await LoopbackCheck.GetProtocolVersionAsync(timeout.Token);
return version == Protocol.Version ? 0 : 1;
