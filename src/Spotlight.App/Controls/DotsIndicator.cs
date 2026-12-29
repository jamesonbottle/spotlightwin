using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Spotlight.App.Styles;

namespace Spotlight.App.Controls;

/// <summary>The only progress visual: three dots lighting in turn.</summary>
public sealed partial class DotsIndicator : UserControl
{
    private const int Count = 3;

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(DotsIndicator),
        new PropertyMetadata(false, (sender, _) => ((DotsIndicator)sender).Update()));

    private readonly Storyboard _blink = new() { RepeatBehavior = RepeatBehavior.Forever };
    private readonly TextBlock[] _dots = new TextBlock[Count];

    public DotsIndicator()
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var step = Motion.Duration("DotStepDuration");
        var dim = (double)Application.Current.Resources["DotDimOpacity"];
        for (var index = 0; index < Count; index++)
        {
            _dots[index] = new TextBlock { Text = "." };
            panel.Children.Add(_dots[index]);

            var frames = new DoubleAnimationUsingKeyFrames { Duration = step * Count };
            for (var slot = 0; slot < Count; slot++)
            {
                frames.KeyFrames.Add(new DiscreteDoubleKeyFrame
                {
                    KeyTime = KeyTime.FromTimeSpan(step * slot),
                    Value = slot == index ? 1 : dim,
                });
            }

            Storyboard.SetTarget(frames, _dots[index]);
            Storyboard.SetTargetProperty(frames, nameof(Opacity));
            _blink.Children.Add(frames);
        }

        Content = panel;
        Visibility = Visibility.Collapsed;
    }

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    /// <summary>What a screen reader says instead of the dots.</summary>
    public string Status
    {
        get => AutomationProperties.GetName(this);
        set => AutomationProperties.SetName(this, value);
    }

    private void Update()
    {
        _blink.Stop();
        Visibility = IsActive ? Visibility.Visible : Visibility.Collapsed;
        if (IsActive && Motion.Enabled)
        {
            _blink.Begin();
        }
    }
}
