using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Spotlight.App.Settings;

namespace Spotlight.App;

internal static class Program
{
    private const string InstanceKey = "Spotlight";

    /// <summary>Removes what is saved for the user and exits; the uninstaller's argument.</summary>
    private const string ForgetArgument = "--forget";

    [STAThread]
    private static int Main(string[] args)
    {
        // Before the single instance check: a running app must not swallow this.
        if (args is [ForgetArgument])
        {
            return Forget();
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        if (!AppInstance.FindOrRegisterForKey(InstanceKey).IsCurrent)
        {
            return 0;
        }

        Application.Start(parameters =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App();
        });
        return 0;
    }

    private static int Forget()
    {
        try
        {
            AutoStart.Set(false);
            UserSettings.RemoveFolder();
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or System.Security.SecurityException)
        {
            return 1;
        }
    }
}
