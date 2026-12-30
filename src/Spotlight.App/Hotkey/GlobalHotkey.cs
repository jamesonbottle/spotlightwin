using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Spotlight.App.Options;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Spotlight.App.Hotkeys;

/// <summary>A system-wide hotkey delivered through the window's message loop.</summary>
internal sealed class GlobalHotkey : IDisposable
{
    private const int Id = 1;

    private readonly HWND _window;

    // Lets the static window procedure find this instance.
    private GCHandle _self;

    private readonly HotkeyOptions _options;

    public unsafe GlobalHotkey(HWND window, HotkeyOptions options)
    {
        _window = window;
        _options = options;
        _self = GCHandle.Alloc(this);
        PInvoke.SetWindowSubclass(window, &Procedure, Id, (nuint)GCHandle.ToIntPtr(_self));
    }

    public event EventHandler? Pressed;

    /// <summary>Takes or gives up the hotkey; it starts out not taken.</summary>
    public void Enable(bool enabled)
    {
        PInvoke.UnregisterHotKey(_window, Id);
        // The fallback stands in while another program holds the primary.
        if (enabled && !TryRegister(_options.Primary))
        {
            TryRegister(_options.Fallback);
        }
    }

    public unsafe void Dispose()
    {
        if (_self.IsAllocated)
        {
            PInvoke.UnregisterHotKey(_window, Id);
            PInvoke.RemoveWindowSubclass(_window, &Procedure, Id);
            _self.Free();
        }
    }

    private bool TryRegister(HotkeyBinding binding)
    {
        var modifiers = HOT_KEY_MODIFIERS.MOD_NOREPEAT
            | (binding.Alt ? HOT_KEY_MODIFIERS.MOD_ALT : default)
            | (binding.Control ? HOT_KEY_MODIFIERS.MOD_CONTROL : default)
            | (binding.Shift ? HOT_KEY_MODIFIERS.MOD_SHIFT : default)
            | (binding.Win ? HOT_KEY_MODIFIERS.MOD_WIN : default);
        return PInvoke.RegisterHotKey(_window, Id, modifiers, (uint)binding.Key);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT Procedure(HWND window, uint message, WPARAM wParam, LPARAM lParam, nuint subclass, nuint data)
    {
        if (message == PInvoke.WM_HOTKEY && GCHandle.FromIntPtr((nint)data).Target is GlobalHotkey hotkey)
        {
            hotkey.Pressed?.Invoke(hotkey, EventArgs.Empty);
            return default;
        }

        return PInvoke.DefSubclassProc(window, message, wParam, lParam);
    }
}
