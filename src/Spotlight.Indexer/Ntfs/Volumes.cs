using Windows.Win32;
using Windows.Win32.Foundation;

namespace Spotlight.Indexer.Ntfs;

/// <summary>Finds the local fixed volumes at run time.</summary>
public static class Volumes
{
    private const uint FixedDrive = 3;
    private const int NameCapacity = 261;

    public static unsafe IReadOnlyList<VolumeInfo> FindFixed()
    {
        var found = new List<VolumeInfo>();
        var drives = PInvoke.GetLogicalDrives();
        var fileSystem = stackalloc char[NameCapacity];
        for (var letter = 'A'; letter <= 'Z'; letter++)
        {
            if ((drives & (1u << (letter - 'A'))) == 0)
            {
                continue;
            }

            var root = $@"{letter}:\";
            fixed (char* path = root)
            {
                if (PInvoke.GetDriveType(new PCWSTR(path)) != FixedDrive)
                {
                    continue;
                }

                uint serial = 0;

                // A locked or unformatted volume has nothing to report.
                if (PInvoke.GetVolumeInformation(
                    new PCWSTR(path), default, 0, &serial, null, null, new PWSTR(fileSystem), NameCapacity))
                {
                    var isNtfs = new PCWSTR(fileSystem).ToString().Equals("NTFS", StringComparison.OrdinalIgnoreCase);
                    found.Add(new VolumeInfo(root, serial, isNtfs));
                }
            }
        }

        return found;
    }
}
