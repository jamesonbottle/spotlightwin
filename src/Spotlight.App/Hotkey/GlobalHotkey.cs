using Spotlight.App.Options;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.Shell;

namespace Spotlight.App.Hotkeys;

/// <summary>A system-wide hotkey delivered through the window's message loop.</summary>
internal sealed class GlobalHotkey : IDisposable
{
    private const int Id = 1;

    private readonly HWND _window;

    // Held so the native side never calls a collected delegate.
    private readonly SUBCLASSPROC _procedure;

    public unsafe GlobalHotkey(HWND window, HotkeyOptions options)
    {
        _window = window;
        _procedure = Procedure;
        PInvoke.SetWindowSubclass(window, _procedure, Id, 0);
        IsRegistered = TryRegister(options.Primary) || TryRegister(options.Fallback);
    }

    public event EventHandler? Pressed;

    public bool IsRegistered { get; }

    public void Dispose()
    {
        PInvoke.UnregisterHotKey(_window, Id);
        PInvoke.RemoveWindowSubclass(_window, _procedure, Id);
    }

    private bool TryRegister(HotkeyBinding binding)
    {
        var modifiers = HOT_KEY_MODIFIERS.MOD_NOREPEAT
            | (binding.Alt ? HOT_KEY_MODIFIERS.MOD_ALT : default)
            | (binding.Control ? HOT_KEY_MODIFIERS.MOD_CONTROL : default)
            | (binding.Shift ? HOT_KEY_MODIFIERS.MOD_SHIFT : default);
        return PInvoke.RegisterHotKey(_window, Id, modifiers, (uint)binding.Key);
    }

    private LRESULT Procedure(HWND window, uint message, WPARAM wParam, LPARAM lParam, nuint subclass, nuint data)
    {
        if (message == PInvoke.WM_HOTKEY)
        {
            Pressed?.Invoke(this, EventArgs.Empty);
            return default;
        }

        return PInvoke.DefSubclassProc(window, message, wParam, lParam);
    }
}
