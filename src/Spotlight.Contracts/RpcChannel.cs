using PolyType;
using StreamJsonRpc;

namespace Spotlight.Contracts;

/// <summary>The one wire format used on both ends of the pipe.</summary>
public static partial class RpcChannel
{
    public static IJsonRpcMessageHandler CreateHandler(Stream stream) =>
        new LengthHeaderMessageHandler(
            stream,
            stream,
            new NerdbankMessagePackFormatter { TypeShapeProvider = Witness.GeneratedTypeShapeProvider });

    [GenerateShapeFor<int>]
    [GenerateShapeFor<IReadOnlyList<FileHit>>]
    private sealed partial class Witness;
}
