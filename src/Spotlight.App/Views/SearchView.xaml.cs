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
using Spotlight.Core.Settings;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace Spotlight.App.Views;

public sealed partial class SearchView : UserControl
{
    private ResultRow? _menuRow;
    private bool _movingSelection;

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
        PlaceScrollIndicator();
        // Focus asked for before the first layout is lost.
        Loaded += (_, _) => FocusQuery();
        ResultList.ContainerContentChanging += OnContainerContentChanging;
        ViewModel.Replacing += (_, rows) => FadeOut(rows);
        // New results are shown where they belong at once; only a move by key scrolls.
        ViewModel.ListChanged += (_, _) =>
        {
            DropReturned();
            ShowMessage();
            PlaceScrollIndicator();
            ShowSelection();
        };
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
            if (row.IsHeader)
            {
                return;
            }

            // A result has its own menu; a notice has only its action, when it has one.
            var admin = ViewModel.CanRunAsAdmin(row);
            var location = ViewModel.CanOpenLocation(row);
            var savable = !row.Result.Item.IsNotice;
            if (!admin && !location && !savable)
            {
                return;
            }

            // In the order the menu declares them.
            RowMenu.Items[0].Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
            RowMenu.Items[1].Visibility = location ? Visibility.Visible : Visibility.Collapsed;

            var saved = ViewModel.IsSaved(row);
            RowMenu.Items[2].Visibility = savable && !saved ? Visibility.Visible : Visibility.Collapsed;
            RowMenu.Items[3].Visibility = savable && saved ? Visibility.Visible : Visibility.Collapsed;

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

    private async void OnNameOrderClicked(object sender, RoutedEventArgs e) =>
        await Settings.SetMostUsedFirstAsync(false);

    private async void OnMostUsedOrderClicked(object sender, RoutedEventArgs e) =>
        await Settings.SetMostUsedFirstAsync(true);

    private async void OnStandardToolsClicked(object sender, RoutedEventArgs e) =>
        await Settings.SetToolsAsync(ToolList.Standard);

    private async void OnAllToolsClicked(object sender, RoutedEventArgs e) =>
        await Settings.SetToolsAsync(ToolList.All);

    private async void OnMostUsedToolsClicked(object sender, RoutedEventArgs e) =>
        await Settings.SetToolsAsync(ToolList.MostUsed);

    private async void OnUserAppsOnlyClicked(object sender, RoutedEventArgs e) =>
        await Settings.SetUserAppsOnlyAsync(UserAppsOnlyItem.IsChecked);

    private async void OnRunAsAdminClicked(object sender, RoutedEventArgs e)
    {
        if (_menuRow is { } row)
        {
            await ViewModel.RunAsAdminAsync(row);
        }
    }

    private async void OnOpenLocationClicked(object sender, RoutedEventArgs e)
    {
        if (_menuRow is { } row)
        {
            await ViewModel.OpenLocationAsync(row);
        }
    }

    private async void OnSaveClicked(object sender, RoutedEventArgs e)
    {
        if (_menuRow is { } row)
        {
            await ViewModel.ToggleSavedAsync(row);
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

        // Containers are reused, so a fade left on one is ended.
        if (args.ItemContainer.ContentTemplateRoot is FrameworkElement content)
        {
            if (row.FadesIn && Motion.Enabled)
            {
                Motion.FadeInReused(content, "ResultFadeInDuration");
            }
            else
            {
                Motion.Show(content);
            }

            row.FadesIn = false;
        }

        // A heading takes no pointer: no highlight, no click. Containers are reused, so set both ways.
        args.ItemContainer.IsHitTestVisible = row.IsEntry;

        // With a row to show, the list has its panel.
        AttachWheel();
        _ = ViewModel.LoadIconAsync(row);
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

        // The heading above the first row is shown with it: nothing else scrolls back to it.
        if (index == 1 && ViewModel.Rows[0].IsHeader)
        {
            index = 0;
        }

        // A row with no container is too far off to scroll to smoothly.
        if (animate && ResultList.ContainerFromIndex(index) is FrameworkElement container)
        {
            container.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = Motion.Enabled });
            return;
        }

        ResultList.ScrollIntoView(ViewModel.Rows[index]);
    }

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private async void OnItemClick(object sender, ItemClickEventArgs e) =>
        await ViewModel.OpenAsync((ResultRow)e.ClickedItem);

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SearchViewModel.SelectedIndex))
        {
            ShowSelection(animate: _movingSelection);
        }
    }

    // The indicator starts at the first item's highlight, so below a heading that leads the list.
    // The list's tag carries the place into its template.
    private void PlaceScrollIndicator()
    {
        var margin = (Thickness)Application.Current.Resources["ScrollIndicatorMargin"];
        if (ViewModel.Rows.Count > 0 && ViewModel.Rows[0].IsHeader)
        {
            margin.Top += (double)Application.Current.Resources["ResultRowHeight"];
        }

        ResultList.Tag = margin;
    }

    // Called while the rows still stand where they are seen.
    private void FadeOut(IReadOnlyList<ResultRow> rows)
    {
        if (!Motion.Enabled)
        {
            return;
        }

        foreach (var row in rows)
        {
            if (ResultList.ContainerFromItem(row) is not ListViewItem container)
            {
                continue;
            }

            var place = container.TransformToVisual(LeavingRows).TransformPoint(default);
            if (place.Y < 0 || place.Y >= LeavingRows.ActualHeight)
            {
                continue;
            }

            var leaving = new ContentPresenter
            {
                Content = row,
                ContentTemplate = ResultList.ItemTemplate,
                Width = container.ActualWidth,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            Canvas.SetLeft(leaving, place.X);
            Canvas.SetTop(leaving, place.Y);
            LeavingRows.Children.Add(leaving);
            Motion.FadeOut(leaving, "ResultFadeOutDuration", () => LeavingRows.Children.Remove(leaving));
        }
    }

    // A row that is listed again is not also drawn on its way out.
    private void DropReturned()
    {
        var listed = ViewModel.Rows.Select(row => row.Result.Item).ToHashSet();
        var cleared = ViewModel.Query.Length == 0;
        for (var index = LeavingRows.Children.Count - 1; index >= 0; index--)
        {
            if (cleared || (LeavingRows.Children[index] is ContentPresenter { Content: ResultRow row }
                && listed.Contains(row.Result.Item)))
            {
                LeavingRows.Children.RemoveAt(index);
            }
        }
    }

    // In the middle of the empty space, or above the rows it must not replace.
    private void ShowMessage()
    {
        var message = ViewModel.Message;
        var empty = ViewModel.Rows.Count == 0;
        FrameworkElement shown = empty ? CenterMessage : MessageRow;
        var wasHidden = shown.Visibility == Visibility.Collapsed;
        MessageText.Text = message;
        CenterMessage.Text = message;
        MessageRow.Visibility = !empty && message.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        CenterMessage.Visibility = empty && message.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (wasHidden && message.Length > 0)
        {
            Motion.FadeIn(shown, "EmptyFadeDuration");
        }
    }
}
