using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Spotlight.App.Styles;

namespace Spotlight.App.Controls;

/// <summary>The only progress visual: dots typed from none to three, the third blinking.</summary>
public sealed partial class DotsIndicator : UserControl
{
    private const string Still = "...";

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(DotsIndicator),
        new PropertyMetadata(false, (sender, _) => ((DotsIndicator)sender).Update()));

    private static readonly string[] Frames = [string.Empty, ".", "..", Still];

    private readonly TextBlock _text = new() { Text = Still, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly DispatcherTimer _timer = new();
    private int _frame;

    public DotsIndicator()
    {
        // Holds the width of three dots, so that nothing moves while they come and go.
        var room = new TextBlock { Text = Still, Opacity = 0 };
        AutomationProperties.SetAccessibilityView(room, AccessibilityView.Raw);
        var panel = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        panel.Children.Add(room);
        panel.Children.Add(_text);

        _timer.Interval = Motion.Duration("DotStepDuration");
        _timer.Tick += (_, _) =>
        {
            // Typed once, then only the third dot blinks.
            _frame = _frame == Frames.Length - 1 ? _frame - 1 : _frame + 1;
            _text.Text = Frames[_frame];
        };
        // A hidden window raises no unload, only a change of its root.
        Loaded += (_, _) =>
        {
            XamlRoot.Changed += OnRootChanged;
            Update();
        };
        Unloaded += (_, _) =>
        {
            if (XamlRoot is { } root)
            {
                root.Changed -= OnRootChanged;
            }

            _timer.Stop();
        };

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

    private void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => Update();

    private void Update()
    {
        Visibility = IsActive ? Visibility.Visible : Visibility.Collapsed;
        if (IsActive && Motion.Enabled && XamlRoot?.IsHostVisible is not false)
        {
            if (!_timer.IsEnabled)
            {
                _frame = 0;
                _text.Text = Frames[_frame];
                _timer.Start();
            }
        }
        else
        {
            _timer.Stop();
            _text.Text = Still;
        }
    }
}
