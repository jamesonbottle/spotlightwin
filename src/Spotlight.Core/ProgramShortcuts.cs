using Spotlight.Core.Options;

namespace Spotlight.Core;

public static class ProgramShortcuts
{
    private const string InternetShortcut = ".url";
    private const string AddressKey = "URL=";

    /// <param name="lines">The file's lines; read only for an internet shortcut.</param>
    public static bool IsListed(string name, Func<IEnumerable<string>> lines, ShortcutOptions options)
    {
        var extension = System.IO.Path.GetExtension(name);
        if (!extension.Equals(InternetShortcut, StringComparison.OrdinalIgnoreCase))
        {
            return options.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }

        var address = lines().FirstOrDefault(line => line.StartsWith(AddressKey, StringComparison.OrdinalIgnoreCase));
        return address is not null
            && options.LauncherSchemes.Any(scheme =>
                address.AsSpan(AddressKey.Length).StartsWith(scheme, StringComparison.OrdinalIgnoreCase));
    }
}
