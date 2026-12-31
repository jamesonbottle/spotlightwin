using System.ComponentModel;
using Windows.Win32;
using Windows.Win32.System.Ioctl;

namespace Spotlight.Indexer.Ntfs;

/// <summary>Reads every name on a volume straight from the master file table.</summary>
public static class MftEnumerator
{
    private const int EndOfData = 38;
    private const int BufferSize = 1024 * 1024;

    public static unsafe void Enumerate(VolumeHandle volume, UsnVisitor visitor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(volume);
        ArgumentNullException.ThrowIfNull(visitor);

        var buffer = GC.AllocateUninitializedArray<byte>(BufferSize, pinned: true);
        var request = new MFT_ENUM_DATA_V0 { StartFileReferenceNumber = 0, LowUsn = 0, HighUsn = long.MaxValue };
        fixed (byte* output = buffer)
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var error = volume.TryControl(
                    PInvoke.FSCTL_ENUM_USN_DATA,
                    &request,
                    sizeof(MFT_ENUM_DATA_V0),
                    output,
                    buffer.Length,
                    out var returned);
                if (error == EndOfData)
                {
                    return;
                }

                if (error != 0)
                {
                    throw new Win32Exception(error);
                }

                if (returned <= sizeof(ulong))
                {
                    return;
                }

                request.StartFileReferenceNumber = BitConverter.ToUInt64(buffer, 0);
                UsnBuffer.Visit(buffer.AsSpan(sizeof(ulong), returned - sizeof(ulong)), visitor);
            }
        }
    }
}
