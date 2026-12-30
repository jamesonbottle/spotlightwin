using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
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
    // WHEEL_DELTA: what one notch of a mouse wheel reports.
    private const int WheelNotch = 120;

    private ResultRow? _menuRow;
    private bool _movingSelection;
    private ScrollViewer? _scroller;
    private double? _wheelTarget;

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
        ResultList.ContainerContentChanging += OnContainerContentChanging;
        // New results are shown where they belong at once; only a move by key scrolls.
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
        // An empty box alone would stay in command mode.
        ViewModel.Query = string.Empty;
        ViewModel.Suggest(string.Empty);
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

    private void OnTextChanged(object sender, TextChangedEventArgs e) => ReadQuery();

    // A space typed at the end leaves the query as it was, so nothing is searched again.
    private void ReadQuery()
    {
        var text = QueryBox.Text;
        // Spaces inside a command are part of it.
        ViewModel.Query = ViewModel.IsCommand ? CommandLine.Prefix + text.Trim() : Matcher.Normalize(text);
        ViewModel.Suggest(text);
    }

    // Refused before it is drawn: a prefix shown for one frame makes the placeholder flicker.
    private void OnBeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
    {
        if (ViewModel.IsCommand || !TryEnterCommandMode(args.NewText, out var rest))
        {
            return;
        }

        args.Cancel = true;
        // Typing the prefix adds nothing else; pasting a whole command does, once this event is over.
        if (rest != sender.Text)
        {
            DispatcherQueue.TryEnqueue(() => ShowCommand(rest));
        }
    }

    // The prefix enters command mode and stays out of the box: the glyph stands for it.
    private bool TryEnterCommandMode(string text, out string rest)
    {
        var entered = CommandLine.IsCommand(text);
        rest = entered ? text.TrimStart()[1..] : text;
        if (entered)
        {
            ViewModel.Query = CommandLine.Prefix + rest.Trim();
            ViewModel.Suggest(rest);
        }

        return entered;
    }

    private void ShowCommand(string text)
    {
        QueryBox.Text = text;
        QueryBox.SelectionStart = text.Length;
    }

    // What is in the box becomes a search again.
    private void LeaveCommandMode()
    {
        ViewModel.Query = string.Empty;
        // A second prefix in the box is a command again.
        if (TryEnterCommandMode(QueryBox.Text, out var rest))
        {
            ShowCommand(rest);
        }
        else
        {
            ReadQuery();
        }
    }

    private void CompleteCommand()
    {
        if (ViewModel.Completion is { } name)
        {
            // Set at once: Enter may come before the box reports the change.
            ViewModel.Query = CommandLine.Prefix + name;
            ShowCommand(name);
            ViewModel.Suggest(name);
        }
    }

    private bool IsAtCommandStart() =>
        ViewModel.IsCommand && QueryBox.SelectionStart == 0 && QueryBox.SelectionLength == 0;

    private async void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var command = KeyMap.Find(e.Key, IsDown(VirtualKey.Control), IsDown(VirtualKey.Shift));
        // Anywhere else the key only deletes text.
        if (command == SearchCommand.LeaveCommandMode && !IsAtCommandStart())
        {
            command = SearchCommand.None;
        }

        // While searching, the key is left to the system.
        if (command == SearchCommand.Complete && !ViewModel.IsCommand)
        {
            command = SearchCommand.None;
        }

        e.Handled = command != SearchCommand.None;
        switch (command)
        {
            case SearchCommand.SelectPrevious:
                MoveSelection(-1);
                break;
            case SearchCommand.SelectNext:
                MoveSelection(1);
                break;
            case SearchCommand.Open:
                await ViewModel.OpenAsync();
                break;
            case SearchCommand.RunAsAdmin:
                await ViewModel.RunFirstAsAdminAsync();
                break;
            case SearchCommand.Complete:
                CompleteCommand();
                break;
            case SearchCommand.LeaveCommandMode:
                LeaveCommandMode();
                break;
            case SearchCommand.Hide:
                HideRequested?.Invoke(this, EventArgs.Empty);
                break;
            case SearchCommand.Quit:
                QuitRequested?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    private void MoveSelection(int delta)
    {
        _movingSelection = true;
        ViewModel.MoveSelection(delta);
        _movingSelection = false;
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

    private async void OnWinKeyClicked(object sender, RoutedEventArgs e) =>
        await Settings.SetOpensWithWinKeyAsync(WinKeyItem.IsChecked);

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

        args.ItemContainer.MinHeight = (double)Application.Current.Resources[
            row.IsHeader ? "HeaderRowHeight" : "ResultRowHeight"];
        args.ItemContainer.IsHitTestVisible = row.IsEntry;
        HookWheel();
        _ = ViewModel.LoadIconAsync(row);
    }

    // Heard on the items panel, inside the scroller, so it is handled before the scroller sees it.
    private void HookWheel()
    {
        if (_scroller is not null || ResultList.ItemsPanelRoot is not { } panel)
        {
            return;
        }

        DependencyObject? parent = panel;
        while (parent is not null and not ScrollViewer)
        {
            parent = VisualTreeHelper.GetParent(parent);
        }

        if (parent is ScrollViewer scroller)
        {
            _scroller = scroller;
            panel.PointerWheelChanged += OnWheel;
            scroller.ViewChanged += (_, e) =>
            {
                if (!e.IsIntermediate)
                {
                    _wheelTarget = null;
                }
            };
        }
    }

    // Each notch moves the end of the glide further, so quick turns add up instead of restarting.
    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        var wheel = e.GetCurrentPoint(ResultList).Properties;
        var delta = wheel.MouseWheelDelta;
        // Parts of a notch come from touchpads and fine wheels, which are smooth already.
        if (_scroller is null || wheel.IsHorizontalMouseWheel || delta % WheelNotch != 0)
        {
            return;
        }

        var step = (double)Application.Current.Resources["WheelStep"];
        var from = _wheelTarget ?? _scroller.VerticalOffset;
        var target = Math.Clamp(from - (delta / WheelNotch * step), 0, _scroller.ScrollableHeight);
        e.Handled = true;
        if (target != from && _scroller.ChangeView(null, target, null, disableAnimation: !Motion.Enabled))
        {
            _wheelTarget = target;
        }
    }

    /// <param name="animate">Scroll there with the platform's animation instead of jumping.</param>
    private void ShowSelection(bool animate = false)
    {
        var index = ViewModel.SelectedIndex;
        ResultList.SelectedIndex = index;
        if (index < 0 || index >= ViewModel.Rows.Count)
        {
            return;
        }

        // The letter comes into view with the first app under it.
        var headed = index > 0 && ViewModel.Rows[index - 1].IsHeader;
        // A row with no container is too far off to scroll to smoothly.
        if (animate && ResultList.ContainerFromIndex(index) is FrameworkElement container)
        {
            var above = headed ? (double)Application.Current.Resources["HeaderRowHeight"] : 0;
            container.StartBringIntoView(new BringIntoViewOptions
            {
                AnimationDesired = Motion.Enabled,
                TargetRect = new Rect(0, -above, container.ActualWidth, container.ActualHeight + above),
            });
            return;
        }

        if (headed)
        {
            ResultList.ScrollIntoView(ViewModel.Rows[index - 1]);
        }

        ResultList.ScrollIntoView(ViewModel.Rows[index]);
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
                ShowSelection(animate: _movingSelection);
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
