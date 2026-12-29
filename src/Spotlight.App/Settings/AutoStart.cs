using Microsoft.Win32;
using Windows.ApplicationModel;

namespace Spotlight.App.Settings;

/// <summary>
/// Start at sign-in: the package's startup task, or the user's Run key when unpackaged.
/// </summary>
internal static class AutoStart
{
    /// <summary>Starts without showing the window.</summary>
    public const string BackgroundArgument = "--background";

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Spotlight";

    /// <summary>Must match the manifest.</summary>
    private const string TaskId = "SpotlightStartup";

    private static bool IsPackaged
    {
        get
        {
            try
            {
                return Package.Current.Id is not null;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    public static async Task<bool> IsEnabledAsync()
    {
        if (IsPackaged)
        {
            return IsOn((await StartupTask.GetAsync(TaskId)).State);
        }

        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    /// <returns>Whether it is on now; Windows refuses one the user turned off elsewhere.</returns>
    public static async Task<bool> SetAsync(bool enabled)
    {
        if (IsPackaged)
        {
            var task = await StartupTask.GetAsync(TaskId);
            if (enabled)
            {
                return IsOn(await task.RequestEnableAsync());
            }

            task.Disable();
            return false;
        }

        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
        {
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" {BackgroundArgument}");
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }

        return enabled;
    }

    private static bool IsOn(StartupTaskState state) =>
        state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
}
