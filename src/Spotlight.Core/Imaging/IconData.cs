namespace Spotlight.Core.Imaging;

/// <summary>An icon as the shell gave it: BGRA, top row first, alpha not premultiplied.</summary>
public sealed record IconData(int Width, int Height, ReadOnlyMemory<byte> Pixels);
