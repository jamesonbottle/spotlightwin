using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Spotlight.Core;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Views;

/// <summary>A left click with a mouse not yet moved opens the first item, wherever the pointer lies.</summary>
public sealed partial class SearchView
{
    private readonly PointerRest _rest = new();

    private void WatchPointer()
    {
        // The rows and the text box mark these handled.
        Surface.AddHandler(PointerMovedEvent, new PointerEventHandler((_, _) => IsPointerResting()), true);
        Surface.AddHandler(PointerWheelChangedEvent, new PointerEventHandler((_, _) => _rest.End()), true);
        Surface.AddHandler(PointerReleasedEvent, new PointerEventHandler(OnPointerUp), true);
    }

    private void StartPointerRest()
    {
        PInvoke.GetCursorPos(out var cursor);
        _rest.Start(cursor.X, cursor.Y);
    }

    private bool IsPointerResting()
    {
        PInvoke.GetCursorPos(out var cursor);
        return _rest.IsResting(
            cursor.X,
            cursor.Y,
            PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXDRAG),
            PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CYDRAG));
    }

    private async void OnPointerUp(object sender, PointerRoutedEventArgs args)
    {
        if (args.Pointer.PointerDeviceType == PointerDeviceType.Mouse
            && args.GetCurrentPoint((UIElement)sender).Properties.PointerUpdateKind
                == PointerUpdateKind.LeftButtonReleased
            && IsPointerResting())
        {
            await ViewModel.OpenFirstAsync();
        }
    }
}
