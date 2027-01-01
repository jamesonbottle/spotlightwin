using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Spotlight.Core.Imaging;

/// <summary>Keeps icons between runs in one file. Saves must not overlap.</summary>
public sealed class IconStore(string folder)
{
    private const int Format = 1;
    private const int BytesPerPixel = 4;
    private const int MaxSide = 256;

    private readonly string _path = Path.Combine(folder, UserData.IconsFile);
    private readonly string _temporary = Path.Combine(folder, UserData.IconsTemporaryFile);

    /// <summary>The name an icon is kept under; a hash, so that no name or path is written.</summary>
    public static string KeyOf(string name, int size)
    {
        ArgumentNullException.ThrowIfNull(name);

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(name.ToUpperInvariant()));
        return string.Create(CultureInfo.InvariantCulture, $"{Convert.ToHexString(hash)}:{size}");
    }

    /// <returns>The stored icons; none when there is no file or it cannot be used.</returns>
    public IReadOnlyDictionary<string, IconData> Load()
    {
        var icons = new Dictionary<string, IconData>(StringComparer.Ordinal);
        try
        {
            if (!File.Exists(_path))
            {
                return icons;
            }

            using var reader = new BinaryReader(File.OpenRead(_path), Encoding.UTF8);
            if (reader.ReadInt32() != Format)
            {
                return icons;
            }

            for (var left = reader.ReadInt32(); left > 0; left--)
            {
                var key = reader.ReadString();
                var width = reader.ReadInt32();
                var height = reader.ReadInt32();
                if (width is < 1 or > MaxSide || height is < 1 or > MaxSide)
                {
                    break;
                }

                var length = width * height * BytesPerPixel;
                var pixels = reader.ReadBytes(length);
                if (pixels.Length != length)
                {
                    break;
                }

                icons[key] = new IconData(width, height, pixels);
            }
        }
        catch (Exception exception) when (exception
            is IOException or UnauthorizedAccessException or FormatException)
        {
            // Read again from the shell; what was complete is kept.
        }

        return icons;
    }

    /// <summary>Replaces the file whole, so that a stopped save leaves the old icons.</summary>
    public void Save(IReadOnlyCollection<KeyValuePair<string, IconData>> icons)
    {
        ArgumentNullException.ThrowIfNull(icons);

        Directory.CreateDirectory(folder);
        using (var writer = new BinaryWriter(File.Create(_temporary), Encoding.UTF8))
        {
            writer.Write(Format);
            writer.Write(icons.Count);
            foreach (var (key, icon) in icons)
            {
                writer.Write(key);
                writer.Write(icon.Width);
                writer.Write(icon.Height);
                writer.Write(icon.Pixels.Span);
            }
        }

        File.Move(_temporary, _path, overwrite: true);
    }
}
