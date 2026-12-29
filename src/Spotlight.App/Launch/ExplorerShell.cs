using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;
using IServiceProvider = Windows.Win32.System.Com.IServiceProvider;

namespace Spotlight.App.Launching;

/// <summary>
/// Asks the running Explorer shell to open something, so that the program is Explorer's child:
/// it outlives this process and never inherits anything from it.
/// </summary>
internal static class ExplorerShell
{
    /// <returns>False when there is no Explorer shell to ask.</returns>
    public static bool TryOpen(string target)
    {
        if (PInvoke.GetShellWindow().IsNull)
        {
            return false;
        }

        try
        {
            if (FindDesktop() is not { } shell)
            {
                return false;
            }

            Execute(shell, target);
            return true;
        }
        catch (Exception exception) when (exception is COMException or InvalidCastException)
        {
            return false;
        }
    }

    /// <summary>The automation object of the desktop view, which lives in Explorer.</summary>
    private static IShellDispatch2? FindDesktop()
    {
        PInvoke.CoCreateInstance<IShellWindows>(
            typeof(ShellWindows).GUID, null, CLSCTX.CLSCTX_LOCAL_SERVER, out var windows).ThrowOnFailure();

        using var desktop = ComVariant.Create((int)PInvoke.CSIDL_DESKTOP);
        using var none = default(ComVariant);
        windows.FindWindowSW(
            desktop,
            none,
            ShellWindowTypeConstants.SWC_DESKTOP,
            out _,
            ShellWindowFindWindowOptions.SWFO_NEEDDISPATCH,
            out var found);
        if (found is not IServiceProvider provider)
        {
            return null;
        }

        provider.QueryService(PInvoke.SID_STopLevelBrowser, typeof(IShellBrowser).GUID, out var browser);
        ((IShellBrowser)browser).QueryActiveShellView(out var view);
        view.GetItemObject((uint)_SVGIO.SVGIO_BACKGROUND, typeof(IDispatch).GUID, out var background);
        ((IShellFolderViewDual)background).get_Application(out var application);
        return (IShellDispatch2)application;
    }

    private static unsafe void Execute(IShellDispatch2 shell, string target)
    {
        var file = Marshal.StringToBSTR(target);
        try
        {
            using var empty = ComVariant.Create(new BStrWrapper(string.Empty));
            using var show = ComVariant.Create((int)SHOW_WINDOW_CMD.SW_SHOWNORMAL);

            // Lets what Explorer starts come to the front; only the foreground process can.
            PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
            shell.ShellExecute(new BSTR((char*)file), empty, empty, empty, show);
        }
        finally
        {
            Marshal.FreeBSTR(file);
        }
    }
}
