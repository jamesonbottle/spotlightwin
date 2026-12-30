using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Spotlight.App.Styles;
using Spotlight.App.ViewModels;
using Spotlight.Core.Matching;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace Spotlight.App.Views;

public sealed partial class SearchView : UserControl
{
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
        ResultList.ContainerContentChanging += (_, args) => Motion.AnimateRow(args.ItemContainer);
    }

    public event EventHandler? QuitRequested;

    public event EventHandler? HideRequested;

    /// <summary>True while the menu is up, false once it has closed.</summary>
    public event EventHandler<bool>? MenuChanged;

    public SearchViewModel ViewModel { get; }

    public SettingsViewModel Settings { get; }

    public void FocusQuery() => QueryBox.Focus(FocusState.Programmatic);

    public void Clear() => QueryBox.Text = string.Empty;

    // A space typed at the end leaves the query as it was, so nothing is searched again.
    private void OnTextChanged(object sender, TextChangedEventArgs e) =>
        ViewModel.Query = Matcher.Normalize(QueryBox.Text);

    private async void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var command = KeyMap.Find(e.Key, IsDown(VirtualKey.Control));
        e.Handled = command != SearchCommand.None;
        switch (command)
        {
            case SearchCommand.SelectPrevious:
                ViewModel.MoveSelection(-1);
                break;
            case SearchCommand.SelectNext:
                ViewModel.MoveSelection(1);
                break;
            case SearchCommand.Open:
                await ViewModel.OpenAsync();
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
        var options = new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };
        // No position when asked from the keyboard.
        if (args.TryGetPosition(Surface, out var point))
        {
            var clearance = (double)Application.Current.Resources["MenuPointerClearance"];
            options.Position = point;
            options.ExclusionRect = new Rect(
                point.X - clearance, point.Y - clearance, 2 * clearance, 2 * clearance);
        }

        SettingsMenu.ShowAt(Surface, options);
    }

    private void OnMenuOpening(object? sender, object e)
    {
        MenuChanged?.Invoke(this, true);
        Settings.Refresh();
    }

    private void OnMenuClosed(object? sender, object e)
    {
        MenuChanged?.Invoke(this, false);
        FocusQuery();
    }

    private void OnStartupClicked(object sender, RoutedEventArgs e) => Settings.SetStartsAtSignIn(StartupItem.IsChecked);

    private async void OnAppsOnlyClicked(object sender, RoutedEventArgs e) =>
        await Settings.SetAppsOnlyAsync(AppsOnlyItem.IsChecked);

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private async void OnItemClick(object sender, ItemClickEventArgs e) =>
        await ViewModel.OpenAsync((ResultRow)e.ClickedItem);

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SearchViewModel.SelectedIndex):
                ResultList.SelectedIndex = ViewModel.SelectedIndex;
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
