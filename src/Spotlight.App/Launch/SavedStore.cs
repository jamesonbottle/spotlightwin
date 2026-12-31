using System.ComponentModel;
using Spotlight.Core;
using Spotlight.Core.Models;

namespace Spotlight.App.Launching;

/// <summary>Keeps the saved items, encrypted, in the user's local app data.</summary>
internal sealed class SavedStore : IDisposable
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), UserData.FolderName);

    private readonly string _path = Path.Combine(Folder, UserData.SavedFile);
    private readonly string _temporary = Path.Combine(Folder, UserData.SavedTemporaryFile);

    // One save at a time: they share the temporary file.
    private readonly SemaphoreSlim _saving = new(1);
    private readonly SavedItems _saved = new();

    public IReadOnlyList<SearchItem> Items => _saved.Items;

    public bool Contains(SearchItem item) => _saved.Contains(item);

    public void Load()
    {
        try
        {
            if (File.Exists(_path) && UserDataProtection.Unprotect(File.ReadAllBytes(_path)) is { } plain)
            {
                _saved.Load(plain);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Start with nothing saved.
        }
    }

    /// <summary>Takes effect at once, even when it cannot be saved.</summary>
    /// <exception cref="Win32Exception">Windows could not encrypt.</exception>
    public async Task ToggleAsync(SearchItem item, CancellationToken cancellationToken)
    {
        _saved.Toggle(item);
        await _saving.WaitAsync(cancellationToken);
        try
        {
            var data = UserDataProtection.Protect(_saved.Serialize());
            Directory.CreateDirectory(Folder);
            await File.WriteAllBytesAsync(_temporary, data, cancellationToken);
            File.Move(_temporary, _path, overwrite: true);
        }
        finally
        {
            _saving.Release();
        }
    }

    public void Dispose() => _saving.Dispose();
}
