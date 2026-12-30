using Microsoft.Win32;
using Spotlight.Core;

namespace Spotlight.App.Settings;

/// <summary>Start at sign-in: the user's Run key.</summary>
internal static class AutoStart
{
    /// <summary>Starts without showing the window.</summary>
    public const string BackgroundArgument = "--background";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(UserData.RunKey);
            return key?.GetValue(UserData.RunValue) is string;
        }
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UserData.RunKey);
        if (enabled)
        {
            key.SetValue(UserData.RunValue, $"\"{Environment.ProcessPath}\" {BackgroundArgument}");
        }
        else
        {
            key.DeleteValue(UserData.RunValue, throwOnMissingValue: false);
        }
    }
}
