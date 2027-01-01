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

    /// <summary>Shows an element at once, ending any fade it was in.</summary>
    public static void Show(UIElement element)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation(nameof(Visual.Opacity));
        visual.Opacity = 1;
    }

    /// <summary>Fades out an element, then calls <paramref name="done"/>.</summary>
    public static void FadeOut(UIElement element, string metric, Action done)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        var animation = compositor.CreateScalarKeyFrameAnimation();
        // Accelerate out.
        animation.InsertKeyFrame(
            1f, 0f, compositor.CreateCubicBezierEasingFunction(new Vector2(1f, 0f), new Vector2(1f, 1f)));
        animation.Duration = Duration(metric);
        visual.StartAnimation(nameof(Visual.Opacity), animation);
        batch.Completed += (_, _) => done();
        batch.End();
    }

    /// <summary>Fades in an element that was not on screen.</summary>
    public static void FadeIn(UIElement element, string metric)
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
            1f, 1f, compositor.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), new Vector2(0f, 1f)));
        animation.Duration = Duration(metric);
        visual.StartAnimation(nameof(Visual.Opacity), animation);
    }
}
