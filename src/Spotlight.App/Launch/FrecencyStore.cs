using System.Globalization;
using System.Text;
using Spotlight.Core.Models;
using Spotlight.Core.Ranking;

namespace Spotlight.App.Launching;

/// <summary>Keeps launch history, encrypted, in the user's local app data.</summary>
internal sealed class FrecencyStore(Frecency frecency)
{
    private const char Separator = '\t';

    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Spotlight");

    private readonly string _path = Path.Combine(Folder, "launches.bin");

    // The unencrypted history of earlier versions.
    private readonly string _plainPath = Path.Combine(Folder, "launches.tsv");

    public void Load()
    {
        try
        {
            if (File.Exists(_plainPath))
            {
                Encrypt();
            }
            else if (File.Exists(_path) && UserProtection.Unprotect(File.ReadAllBytes(_path)) is { } data)
            {
                Import(Encoding.UTF8.GetString(data).Split('\n', StringSplitOptions.RemoveEmptyEntries));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // History only refines the order; start without it.
        }
    }

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        if (Protect() is not { } data)
        {
            return;
        }

        Directory.CreateDirectory(Folder);
        var temporary = _path + ".tmp";
        await File.WriteAllBytesAsync(temporary, data, cancellationToken);
        File.Move(temporary, _path, overwrite: true);
    }

    // Replaces the plain file at once, not only after the next launch.
    private void Encrypt()
    {
        Import(File.ReadLines(_plainPath));
        if (Protect() is { } data)
        {
            File.WriteAllBytes(_path, data);
            File.Delete(_plainPath);
        }
    }

    private void Import(IEnumerable<string> lines) => frecency.Import(lines.Select(Parse).OfType<LaunchRecord>());

    private byte[]? Protect()
    {
        var lines = frecency.Export().Select(record => string.Create(
            CultureInfo.InvariantCulture,
            $"{record.Id}{Separator}{record.Score}{Separator}{record.At.UtcTicks}"));
        return UserProtection.Protect(Encoding.UTF8.GetBytes(string.Join('\n', lines)));
    }

    private static LaunchRecord? Parse(string line)
    {
        var parts = line.Split(Separator);
        return parts.Length == 3
            && double.TryParse(parts[1], CultureInfo.InvariantCulture, out var score)
            && long.TryParse(parts[2], CultureInfo.InvariantCulture, out var ticks)
            && ticks >= 0 && ticks <= DateTimeOffset.MaxValue.Ticks
                ? new LaunchRecord(parts[0], score, new DateTimeOffset(ticks, TimeSpan.Zero))
                : null;
    }
}
