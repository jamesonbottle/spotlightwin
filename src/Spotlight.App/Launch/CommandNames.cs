using System.Security;
using Microsoft.Win32;
using Spotlight.Core;
using Spotlight.Core.Options;

namespace Spotlight.App.Launching;

/// <summary>Programs a command can name: those on the search path and those registered by name.</summary>
internal sealed class CommandNames(CommandOptions options, TimeSpan refreshAge, TimeProvider time)
{
    private const string PathVariable = "Path";
    private const string AppPathsKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";
    private const string NetworkPrefix = @"\\";

    private Task<IReadOnlyCollection<string>>? _names;
    private DateTimeOffset _readAt;

    public IReadOnlyList<string> Preferred => options.Preferred;

    /// <summary>Starts a new read when the names are old.</summary>
    public void RefreshIfStale()
    {
        var now = time.GetUtcNow();
        if (_names is null || _names.IsFaulted || (_names.IsCompleted && now - _readAt >= refreshAge))
        {
            _readAt = now;
            _names = Task.Run(Read);
        }
    }

    public Task<IReadOnlyCollection<string>> GetAsync()
    {
        if (_names is null || _names.IsFaulted)
        {
            RefreshIfStale();
        }

        return _names!;
    }

    private IReadOnlyCollection<string> Read()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in OnSearchPath().Concat(Registered(Registry.CurrentUser))
            .Concat(Registered(Registry.LocalMachine)))
        {
            if (CommandCompletion.NameOf(file, options) is { } name)
            {
                names.Add(name);
            }
        }

        return names;
    }

    // Read from the system's settings: this process's copy dates from when it started.
    private static IEnumerable<string> OnSearchPath() =>
        new[] { EnvironmentVariableTarget.Machine, EnvironmentVariableTarget.User }
            .SelectMany(target => (Environment.GetEnvironmentVariable(PathVariable, target) ?? string.Empty)
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(folder => !folder.StartsWith(NetworkPrefix, StringComparison.Ordinal))
            .SelectMany(FilesIn);

    private static List<string> FilesIn(string folder)
    {
        try
        {
            return Directory.Exists(folder)
                ? Directory.EnumerateFiles(folder, "*", new EnumerationOptions { IgnoreInaccessible = true })
                    .Select(path => Path.GetFileName(path))
                    .ToList()
                : [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return [];
        }
    }

    private static string[] Registered(RegistryKey hive)
    {
        try
        {
            using var key = hive.OpenSubKey(AppPathsKey);
            return key?.GetSubKeyNames() ?? [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return [];
        }
    }
}
