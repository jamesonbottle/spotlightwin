using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Styles;

/// <summary>Fades from the metrics table; instant when system animations are off.</summary>
internal static class Motion
{
    public static unsafe bool Enabled
    {
        get
        {
            BOOL enabled = true;
            PInvoke.SystemParametersInfo(
                SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETCLIENTAREAANIMATION, 0, &enabled, 0);
            return enabled;
        }
    }

    public static TimeSpan Duration(string metric) =>
        TimeSpan.FromMilliseconds((double)Application.Current.Resources[metric]);

    /// <summary>Decelerates from the first moment: for something that should be there at once.</summary>
    public static Vector2 Quick => new(0f, 1f);

    /// <summary>Starts slowly enough that the first frame is faint: for rows that arrive late.</summary>
    public static Vector2 Gentle => new(0.58f, 1f);

    /// <summary>Shows an element in full, ending any fade it is in.</summary>
    public static void Show(UIElement element)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation(nameof(Visual.Opacity));
        visual.Opacity = 1;
    }

    /// <summary>Fades in an element that was not on screen.</summary>
    public static void FadeIn(UIElement element, string metric, Vector2 landing)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation(nameof(Visual.Opacity));
        if (!Enabled)
        {
            visual.Opacity = 1;
            return;
        }

        var compositor = visual.Compositor;
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, 0f);
        // Decelerate in.
        animation.InsertKeyFrame(
            1f, 1f, compositor.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), landing));
        animation.Duration = Duration(metric);
        visual.StartAnimation(nameof(Visual.Opacity), animation);
    }
}
