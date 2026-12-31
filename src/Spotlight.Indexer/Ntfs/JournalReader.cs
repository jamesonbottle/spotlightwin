using System.ComponentModel;
using Windows.Win32;
using Windows.Win32.System.Ioctl;

namespace Spotlight.Indexer.Ntfs;

/// <summary>Reads what changed on a volume since a journal position.</summary>
public static class JournalReader
{
    // The journal no longer has the position, or is not the one it came from.
    private const int InvalidParameter = 87;
    private const int DeleteInProgress = 1178;
    private const int NotActive = 1179;
    private const int EntryDeleted = 1181;
    private const int BufferSize = 64 * 1024;

    /// <summary>Visits the changes from <paramref name="position"/> and moves it past them.</summary>
    /// <returns>False when the changes are lost and the volume has to be scanned again.</returns>
    public static unsafe bool TryRead(
        VolumeHandle volume, ulong journalId, ref long position, UsnVisitor visitor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(volume);
        ArgumentNullException.ThrowIfNull(visitor);

        var state = volume.QueryJournal();
        if (state.JournalId != journalId || position < state.FirstUsn || position > state.NextUsn)
        {
            return false;
        }

        var buffer = GC.AllocateUninitializedArray<byte>(BufferSize, pinned: true);
        fixed (byte* output = buffer)
        {
            // Changes made while reading wait for the next call, so a busy volume cannot hold it.
            while (position < state.NextUsn)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var request = new READ_USN_JOURNAL_DATA_V0
                {
                    StartUsn = position,
                    ReasonMask = uint.MaxValue,
                    UsnJournalID = journalId,
                };
                var error = volume.TryControl(
                    PInvoke.FSCTL_READ_USN_JOURNAL,
                    &request,
                    sizeof(READ_USN_JOURNAL_DATA_V0),
                    output,
                    buffer.Length,
                    out var returned);
                if (error is InvalidParameter or DeleteInProgress or NotActive or EntryDeleted)
                {
                    return false;
                }

                if (error != 0)
                {
                    throw new Win32Exception(error);
                }

                if (returned <= sizeof(long))
                {
                    break;
                }

                UsnBuffer.Visit(buffer.AsSpan(sizeof(long), returned - sizeof(long)), visitor);
                position = BitConverter.ToInt64(buffer, 0);
            }
        }

        return true;
    }
}
