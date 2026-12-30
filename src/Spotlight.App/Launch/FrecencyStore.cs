using System.ComponentModel;
using System.Text;
using Spotlight.Core;
using Spotlight.Core.Ranking;

namespace Spotlight.App.Launching;

/// <summary>Keeps launch history, encrypted, in the user's local app data.</summary>
internal sealed class FrecencyStore(Frecency frecency)
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), UserData.FolderName);

    private readonly string _path = Path.Combine(Folder, UserData.HistoryFile);
    private readonly string _temporary = Path.Combine(Folder, UserData.HistoryTemporaryFile);

    public void Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return;
            }

            var stored = File.ReadAllBytes(_path);
            var plain = UserDataProtection.Unprotect(stored);
            var records = LaunchHistoryText.Parse(Encoding.UTF8.GetString(plain ?? stored));
            frecency.Import(records);

            // Earlier versions wrote plain text, which must not stay on disk until the next launch.
            if (plain is null && records.Count > 0)
            {
                File.WriteAllBytes(_temporary, Encrypt());
                File.Move(_temporary, _path, overwrite: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            // History only refines the order; start without it.
        }
    }

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        var data = Encrypt();
        Directory.CreateDirectory(Folder);
        await File.WriteAllBytesAsync(_temporary, data, cancellationToken);
        File.Move(_temporary, _path, overwrite: true);
    }

    private byte[] Encrypt() =>
        UserDataProtection.Protect(Encoding.UTF8.GetBytes(LaunchHistoryText.Format(frecency.Export())));
}
