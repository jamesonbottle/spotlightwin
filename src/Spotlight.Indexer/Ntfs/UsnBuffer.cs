using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32.System.Ioctl;

namespace Spotlight.Indexer.Ntfs;

/// <summary>Walks the records the volume returns after the leading continuation value.</summary>
internal static class UsnBuffer
{
    private const uint DirectoryAttribute = 0x10;

    public static void Visit(ReadOnlySpan<byte> records, UsnVisitor visitor)
    {
        while (records.Length >= Unsafe.SizeOf<USN_RECORD_V2>())
        {
            var record = MemoryMarshal.Read<USN_RECORD_V2>(records);
            var length = (int)record.RecordLength;
            if (length <= 0 || length > records.Length)
            {
                return;
            }

            if (record.MajorVersion == 2)
            {
                var name = MemoryMarshal.Cast<byte, char>(
                    records.Slice(record.FileNameOffset, record.FileNameLength));
                visitor(
                    new UsnEntry(
                        record.FileReferenceNumber,
                        record.ParentFileReferenceNumber,
                        record.Reason,
                        (record.FileAttributes & DirectoryAttribute) != 0),
                    name);
            }

            records = records[length..];
        }
    }
}
