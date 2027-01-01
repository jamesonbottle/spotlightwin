using Microsoft.Extensions.Logging;
using Spotlight.Core;
using Spotlight.Core.Settings;

namespace Spotlight.App.Settings;

/// <summary>What the user chose in the menu, kept in local app data.</summary>
internal sealed partial class UserSettings : IDisposable
{
    private readonly SettingsStore _store = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), UserData.FolderName));

    // One save at a time: they share the temporary file.
    private readonly SemaphoreSlim _saving = new(1);
    private readonly AppSettings _settings;

    public UserSettings(ILogger<UserSettings> logger)
    {
        _settings = _store.Load(out var invalid);
        if (invalid)
        {
            InvalidSettings(logger);
        }
    }

    public event EventHandler? AppsOnlyChanged;

    public event EventHandler? UserAppsOnlyChanged;

    public event EventHandler? OpensWithWinKeyChanged;

    public event EventHandler? ToolsChanged;

    public event EventHandler? MostUsedFirstChanged;

    public bool AppsOnly => _settings.AppsOnly;

    public bool UserAppsOnly => _settings.NarrowsToUserApps;

    public bool OpensWithWinKey => _settings.OpensWithWinKey;

    public ToolList Tools => _settings.Tools;

    public bool MostUsedFirst => _settings.MostUsedFirst;

    /// <summary>Takes effect at once, even when it cannot be saved.</summary>
    public Task SetAppsOnlyAsync(bool appsOnly, CancellationToken cancellationToken)
    {
        _settings.AppsOnly = appsOnly;
        AppsOnlyChanged?.Invoke(this, EventArgs.Empty);
        return SaveAsync(cancellationToken);
    }

    /// <inheritdoc cref="SetAppsOnlyAsync"/>
    public Task SetUserAppsOnlyAsync(bool userAppsOnly, CancellationToken cancellationToken)
    {
        _settings.UserAppsOnly = userAppsOnly;
        UserAppsOnlyChanged?.Invoke(this, EventArgs.Empty);
        return SaveAsync(cancellationToken);
    }

    /// <inheritdoc cref="SetAppsOnlyAsync"/>
    public Task SetOpensWithWinKeyAsync(bool opensWithWinKey, CancellationToken cancellationToken)
    {
        _settings.OpensWithWinKey = opensWithWinKey;
        OpensWithWinKeyChanged?.Invoke(this, EventArgs.Empty);
        return SaveAsync(cancellationToken);
    }

    /// <inheritdoc cref="SetAppsOnlyAsync"/>
    public Task SetToolsAsync(ToolList tools, CancellationToken cancellationToken)
    {
        _settings.Tools = tools;
        ToolsChanged?.Invoke(this, EventArgs.Empty);
        return SaveAsync(cancellationToken);
    }

    /// <inheritdoc cref="SetAppsOnlyAsync"/>
    public Task SetMostUsedFirstAsync(bool mostUsedFirst, CancellationToken cancellationToken)
    {
        _settings.MostUsedFirst = mostUsedFirst;
        MostUsedFirstChanged?.Invoke(this, EventArgs.Empty);
        return SaveAsync(cancellationToken);
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        await _saving.WaitAsync(cancellationToken);
        try
        {
            await _store.SaveAsync(_settings, cancellationToken);
        }
        finally
        {
            _saving.Release();
        }
    }

    public void Dispose() => _saving.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Invalid settings file, defaults used")]
    private static partial void InvalidSettings(ILogger logger);
}
