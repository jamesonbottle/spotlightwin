using PolyType;
using StreamJsonRpc;

namespace Spotlight.Contracts;

[JsonRpcContract]
[GenerateShape(IncludeMethods = MethodShapeFlags.PublicInstance)]
public partial interface IProtocolService
{
    Task<int> GetProtocolVersionAsync(CancellationToken cancellationToken);
}
