using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Spotlight.App.Styles;
using Spotlight.App.ViewModels;
using Spotlight.Core;
using Spotlight.Core.Matching;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace Spotlight.App.Views;

public sealed partial class SearchView : UserControl
{
    private ResultRow? _menuRow;
    private SmoothScroll? _scroll;
    private bool _stepping;

    public SearchView(SearchViewModel viewModel, SettingsViewModel settings)
    {
        ViewModel = viewModel;
        Settings = settings;
        InitializeComponent();
        // The text box would otherwise show its own menu.
        QueryBox.ContextFlyout = null;
        QueryBox.SelectionFlyout = null;
        // Opened by hand to place it; the text box may mark the request handled.
        Surface.AddHandler(
            ContextRequestedEvent,
            new TypedEventHandler<UIElement, ContextRequestedEventArgs>(OnContextRequested),
            handledEventsToo: true);
        ViewModel.PropertyChanged += OnViewModelChanged;
        // Focus asked for before the first layout is lost.
        Loaded += (_, _) => FocusQuery();
        ResultList.Loaded += (_, _) => _scroll ??= SmoothScroll.Attach(ResultList);
        ResultList.ContainerContentChanging += OnContainerContentChanging;
        ViewModel.LayoutChanged += (_, _) => ShowSelection();
    }

    public event EventHandler? QuitRequested;

    public event EventHandler? HideRequested;

    /// <summary>True while the menu is up, false once it has closed.</summary>
    public event EventHandler<bool>? MenuChanged;

    public SearchViewModel ViewModel { get; }

    public SettingsViewModel Settings { get; }

    public void FocusQuery() => QueryBox.Focus(FocusState.Programmatic);

    public void Clear()
    {
        QueryBox.Text = string.Empty;
        // With nothing typed there is no change to react to.
        ViewModel.Reload();
    }

    /// <summary>Brings the list up to date as the window is shown.</summary>
    public void Reveal()
    {
        ViewModel.Reload();
        ShowSelection();
        // Rows kept from the last time may now be on a monitor of another scale.
        foreach (var row in ViewModel.Rows.Where(row => ResultList.ContainerFromItem(row) is not null))
        {
            _ = ViewModel.LoadIconAsync(row);
        }
    }

    // A space typed at the end leaves the query as it was, so nothing is searched again.
    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        // Spaces inside a command are part of it.
        var text = QueryBox.Text;
        ViewModel.Query = CommandLine.IsCommand(text) ? text.Trim() : Matcher.Normalize(text);
    }

    private async void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var command = KeyMap.Find(e.Key, IsDown(VirtualKey.Control), IsDown(VirtualKey.Shift));
        e.Handled = command != SearchCommand.None;
        switch (command)
        {
            case SearchCommand.SelectPrevious:
                Step(-1);
                break;
            case SearchCommand.SelectNext:
                Step(1);
                break;
            case SearchCommand.Open:
                await ViewModel.OpenAsync();
                break;
            case SearchCommand.RunAsAdmin:
                await ViewModel.RunFirstAsAdminAsync();
                break;
            case SearchCommand.Hide:
                HideRequested?.Invoke(this, EventArgs.Empty);
                break;
            case SearchCommand.Quit:
                QuitRequested?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    // A menu window that opens under a resting pointer shows the busy cursor until the pointer
    // moves (microsoft-ui-xaml#12516), so the menu is kept clear of it.
    private void OnContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        args.Handled = true;
        var menu = SettingsMenu;
        if (RowUnder(args) is { } row)
        {
            // A result has its own menu, and none when there is nothing to offer.
            if (!ViewModel.CanRunAsAdmin(row))
            {
                return;
            }

            _menuRow = row;
            menu = RowMenu;
        }

        var options = new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };
        // No position when asked from the keyboard.
        if (args.TryGetPosition(Surface, out var point))
        {
            var clearance = (double)Application.Current.Resources["MenuPointerClearance"];
            options.Position = point;
            options.ExclusionRect = new Rect(
                point.X - clearance, point.Y - clearance, 2 * clearance, 2 * clearance);
        }

        menu.ShowAt(Surface, options);
    }

    private void OnMenuOpening(object? sender, object e)
    {
        MenuChanged?.Invoke(this, true);
        Settings.Refresh();
    }

    private void OnRowMenuOpening(object? sender, object e) => MenuChanged?.Invoke(this, true);

    private void OnMenuClosed(object? sender, object e)
    {
        MenuChanged?.Invoke(this, false);
        FocusQuery();
    }

    private void OnStartupClicked(object sender, RoutedEventArgs e) => Settings.SetStartsAtSignIn(StartupItem.IsChecked);

    private async void OnAppsOnlyClicked(object sender, RoutedEventArgs e) =>
        await Settings.SetAppsOnlyAsync(AppsOnlyItem.IsChecked);

    private async void OnUserAppsOnlyClicked(object sender, RoutedEventArgs e) =>
        await Settings.SetUserAppsOnlyAsync(UserAppsOnlyItem.IsChecked);

    private async void OnRunAsAdminClicked(object sender, RoutedEventArgs e)
    {
        if (_menuRow is { } row)
        {
            await ViewModel.RunAsAdminAsync(row);
        }
    }

    // Found by position: the event's source did not lead back to the row under the pointer.
    private ResultRow? RowUnder(ContextRequestedEventArgs args) =>
        // Rows scrolled out of the list are still laid out, behind the query row.
        IsOver(args, ResultList)
            ? ViewModel.Rows.FirstOrDefault(row =>
                ResultList.ContainerFromItem(row) is FrameworkElement container && IsOver(args, container))
            : null;

    private static bool IsOver(ContextRequestedEventArgs args, FrameworkElement element) =>
        args.TryGetPosition(element, out var point)
        && point.X >= 0 && point.X < element.ActualWidth
        && point.Y >= 0 && point.Y < element.ActualHeight;

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.Item is not ResultRow row)
        {
            return;
        }

        args.ItemContainer.IsHitTestVisible = row.IsEntry;
        _ = ViewModel.LoadIconAsync(row);
    }

    private void ShowSelection()
    {
        var index = ViewModel.SelectedIndex;
        ResultList.SelectedIndex = index;
        if (index < 0 || index >= ViewModel.Rows.Count)
        {
            return;
        }

        // The letter comes into view with the first app under it.
        var first = index > 0 && ViewModel.Rows[index - 1].IsHeader ? index - 1 : index;
        // Arrow keys glide there; a new list is shown where it belongs at once.
        if (_stepping && _scroll is not null)
        {
            var height = (double)Application.Current.Resources["ResultRowHeight"];
            _scroll.Reveal(first * height, (index + 1) * height);
            return;
        }

        _scroll?.Stop();
        if (first != index)
        {
            ResultList.ScrollIntoView(ViewModel.Rows[first]);
        }

        ResultList.ScrollIntoView(ViewModel.Rows[index]);
    }

    private void Step(int delta)
    {
        _stepping = true;
        ViewModel.MoveSelection(delta);
        _stepping = false;
    }

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private async void OnItemClick(object sender, ItemClickEventArgs e) =>
        await ViewModel.OpenAsync((ResultRow)e.ClickedItem);

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SearchViewModel.SelectedIndex):
                ShowSelection();
                break;
            case nameof(SearchViewModel.Message):
                var wasHidden = MessageRow.Visibility == Visibility.Collapsed;
                MessageText.Text = ViewModel.Message;
                MessageRow.Visibility = ViewModel.Message.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (wasHidden && ViewModel.Message.Length > 0)
                {
                    Motion.FadeIn(MessageRow, "EmptyFadeDuration");
                }

                break;
        }
    }
}
