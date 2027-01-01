using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Spotlight.App.Styles;
using Spotlight.App.ViewModels;
using Spotlight.Core;
using Windows.Foundation;

namespace Spotlight.App.Views;

/// <summary>
/// While files are searched, each place in the list that comes to show something else fades from
/// the old to the new. Nothing moves, and what stays the same is left alone.
/// </summary>
public sealed partial class SearchView
{
    // When each row content last started to fade in, and for which row: containers are reused.
    private readonly Dictionary<UIElement, (ResultRow Row, long Started)> _fades = [];
    private Dictionary<int, Placed>? _before;
    private (string Text, Point At)? _messageBefore;
    private bool _onScreen;

    private sealed record Placed(ResultRow Row, FrameworkElement Content, Point At);

    private void RememberList()
    {
        var animate = _onScreen && ViewModel.AnimatesRows && Motion.Enabled;
        _before = animate ? PlacedRows() : null;
        _messageBefore = animate && MessageShown() is { } message
            ? (message.Text, PlaceOf(message))
            : null;
    }

    private void FadeList()
    {
        if (_before is not { } before)
        {
            return;
        }

        _before = null;
        // The new rows have their places only after a layout.
        ResultList.UpdateLayout();
        var after = PlacedRows();
        static bool Same(Placed x, Placed y) => ResultRow.Same(x.Row, y.Row);
        // The old first: the new rows may be shown by the same elements.
        foreach (var place in RowFades.Changed(before, after, Same))
        {
            var old = before[place];
            var ghost = new ContentPresenter
            {
                Content = old.Row,
                ContentTemplate = ResultList.ItemTemplate,
                Width = old.Content.ActualWidth,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            FadeAway(ghost, old.At, OpacityOf(old));
        }

        var now = Environment.TickCount64;
        foreach (var place in RowFades.Changed(after, before, Same))
        {
            var row = after[place];
            _fades[row.Content] = (row.Row, now);
            Motion.FadeIn(row.Content, "RowFadeInDuration");
        }

        if (_messageBefore is { } gone && MessageShown() is null)
        {
            FadeAway(new TextBlock { Text = gone.Text }, gone.At, from: 1);
        }
    }

    private void FadeAway(FrameworkElement ghost, Point at, double from)
    {
        Canvas.SetLeft(ghost, at.X);
        Canvas.SetTop(ghost, at.Y);
        Leaving.Children.Add(ghost);
        Motion.FadeOut(ghost, "RowFadeOutDuration", from, () => Leaving.Children.Remove(ghost));
    }

    // A row replaced while still fading in leaves from as far as it had come.
    private double OpacityOf(Placed placed) =>
        _fades.TryGetValue(placed.Content, out var fade) && ResultRow.Same(fade.Row, placed.Row)
            ? RowFades.OpacityAt(
                (Environment.TickCount64 - fade.Started) / Motion.Duration("RowFadeInDuration").TotalMilliseconds)
            : 1;

    // The rows in view, by their place counted in row heights.
    private Dictionary<int, Placed> PlacedRows()
    {
        var rows = new Dictionary<int, Placed>();
        if (ResultList.ItemsPanelRoot is not { } panel)
        {
            return rows;
        }

        var height = (double)Application.Current.Resources["ResultRowHeight"];
        foreach (var container in panel.Children.OfType<ListViewItem>())
        {
            if (ResultList.ItemFromContainer(container) is not ResultRow row
                || container.ContentTemplateRoot is not FrameworkElement content)
            {
                continue;
            }

            var top = container.TransformToVisual(ResultList).TransformPoint(default).Y;
            if (top > -height / 2 && top < ResultList.ActualHeight - (height / 2))
            {
                var at = PlaceOf(content);
                rows[(int)Math.Round(at.Y / height)] = new Placed(row, content, at);
            }
        }

        return rows;
    }

    private Point PlaceOf(UIElement element) => element.TransformToVisual(Leaving).TransformPoint(default);

    private TextBlock? MessageShown() =>
        CenterMessage.Visibility == Visibility.Visible ? CenterMessage
        : MessageRow.Visibility == Visibility.Visible ? MessageText
        : null;

    private void StopFades()
    {
        _onScreen = false;
        _before = null;
        _fades.Clear();
        Leaving.Children.Clear();
    }
}
