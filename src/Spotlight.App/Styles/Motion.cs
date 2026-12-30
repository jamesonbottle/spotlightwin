using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Spotlight.App.Styles;

/// <summary>Fades and moves from the metrics table; instant when system animations are off.</summary>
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

    public static void Fade(UIElement element, bool visible, string metric, Action? completed = null)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var target = visible ? 1f : 0f;
        visual.StopAnimation(nameof(Visual.Opacity));
        if (!Enabled)
        {
            visual.Opacity = target;
            completed?.Invoke();
            return;
        }

        var compositor = visual.Compositor;
        var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        visual.StartAnimation(nameof(Visual.Opacity), OpacityAnimation(compositor, visible, Duration(metric)));
        batch.Completed += (_, _) => completed?.Invoke();
        batch.End();
    }

    /// <summary>Fades in an element that was not on screen.</summary>
    public static void FadeIn(UIElement element, string metric)
    {
        ElementCompositionPreview.GetElementVisual(element).Opacity = 0;
        Fade(element, visible: true, metric);
    }

    /// <summary>Rows fade in, fade out and slide to their new place; nothing else moves.</summary>
    public static void AnimateRow(UIElement row)
    {
        var visual = ElementCompositionPreview.GetElementVisual(row);
        if (!Enabled)
        {
            visual.ImplicitAnimations = null;
            ElementCompositionPreview.SetImplicitShowAnimation(row, null);
            ElementCompositionPreview.SetImplicitHideAnimation(row, null);
            return;
        }

        var compositor = visual.Compositor;
        var move = compositor.CreateVector3KeyFrameAnimation();
        move.Target = nameof(Visual.Offset);
        move.InsertExpressionKeyFrame(1f, "this.FinalValue", Decelerate(compositor));
        move.Duration = Duration("RowMoveDuration");
        var implicitAnimations = compositor.CreateImplicitAnimationCollection();
        implicitAnimations[nameof(Visual.Offset)] = move;
        visual.ImplicitAnimations = implicitAnimations;

        ElementCompositionPreview.SetImplicitShowAnimation(
            row, OpacityAnimation(compositor, visible: true, Duration("RowFadeInDuration")));
        ElementCompositionPreview.SetImplicitHideAnimation(
            row, OpacityAnimation(compositor, visible: false, Duration("RowFadeOutDuration")));
    }

    private static ScalarKeyFrameAnimation OpacityAnimation(Compositor compositor, bool visible, TimeSpan duration)
    {
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.Target = nameof(Visual.Opacity);
        animation.InsertKeyFrame(
            1f, visible ? 1f : 0f, visible ? Decelerate(compositor) : Accelerate(compositor));
        animation.Duration = duration;
        return animation;
    }

    private static CubicBezierEasingFunction Decelerate(Compositor compositor) =>
        compositor.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), new Vector2(0f, 1f));

    private static CubicBezierEasingFunction Accelerate(Compositor compositor) =>
        compositor.CreateCubicBezierEasingFunction(new Vector2(1f, 0f), new Vector2(1f, 1f));
}
