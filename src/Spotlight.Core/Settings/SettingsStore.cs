using System.Text.Json;
using System.Text.Json.Serialization;

namespace Spotlight.Core.Settings;

/// <summary>Keeps the user's settings as JSON in one folder. Saves must not overlap.</summary>
public sealed class SettingsStore(string folder)
{
    private readonly string _path = Path.Combine(folder, UserData.SettingsFile);
    private readonly string _temporary = Path.Combine(folder, UserData.SettingsTemporaryFile);

    /// <summary>The stored settings, or the defaults when there are none or they cannot be used.</summary>
    /// <param name="invalid">True when a file is there but could not be used.</param>
    public AppSettings Load(out bool invalid)
    {
        invalid = false;
        try
        {
            if (!File.Exists(_path))
            {
                return new AppSettings();
            }

            var stored = JsonSerializer.Deserialize(File.ReadAllBytes(_path), SettingsJson.Default.AppSettings);
            invalid = stored is null;
            return stored ?? new AppSettings();
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            invalid = true;
            return new AppSettings();
        }
    }

    /// <summary>Replaces the file whole, so that a stopped save leaves the old settings.</summary>
    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(settings, SettingsJson.Default.AppSettings);
        Directory.CreateDirectory(folder);
        await File.WriteAllBytesAsync(_temporary, data, cancellationToken).ConfigureAwait(false);
        File.Move(_temporary, _path, overwrite: true);
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
