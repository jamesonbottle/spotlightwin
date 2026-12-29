using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Windowing;

/// <summary>
/// Makes the whole window client area. The borderless presenter keeps a dialog frame, which shows
/// as a white line, and puts the style back if it is cleared.
/// </summary>
internal static class WindowFrame
{
    private const int Id = 2;

    public static unsafe void Remove(HWND window)
    {
        PInvoke.SetWindowSubclass(window, &Procedure, Id, 0);
        // Has the size recalculated now that the procedure answers for it.
        PInvoke.SetWindowPos(
            window,
            HWND.Null,
            0,
            0,
            0,
            0,
            SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED | SET_WINDOW_POS_FLAGS.SWP_NOMOVE
                | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER
                | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);

        // Cosmetic: a refusal leaves the system's look and nothing else changes.
        var color = PInvoke.DWMWA_COLOR_NONE;
        _ = PInvoke.DwmSetWindowAttribute(
            window, DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, &color, sizeof(uint));
        var corners = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND;
        _ = PInvoke.DwmSetWindowAttribute(
            window,
            DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE,
            &corners,
            sizeof(DWM_WINDOW_CORNER_PREFERENCE));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe LRESULT Procedure(
        HWND window, uint message, WPARAM wParam, LPARAM lParam, nuint subclass, nuint data)
    {
        // Leaving the proposed rectangle as it is gives the client area the whole window.
        if (message == PInvoke.WM_NCCALCSIZE && wParam.Value != 0)
        {
            return default;
        }

        if (message == PInvoke.WM_NCDESTROY)
        {
            PInvoke.RemoveWindowSubclass(window, &Procedure, Id);
        }

        return PInvoke.DefSubclassProc(window, message, wParam, lParam);
    }
}
