using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Spotlight.App.Styles;
using Spotlight.App.ViewModels;
using Spotlight.Core.Input;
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
        QueryBox.ContextFlyout = SettingsMenu;
        QueryBox.SelectionFlyout = null;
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

    private void OnTextChanged(object sender, TextChangedEventArgs e) => ViewModel.Query = QueryBox.Text;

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

    private async void OnMenuOpening(object? sender, object e)
    {
        MenuChanged?.Invoke(this, true);
        await Settings.RefreshAsync();
    }

    private void OnMenuClosed(object? sender, object e)
    {
        Settings.CancelRecording();
        MenuChanged?.Invoke(this, false);
        FocusQuery();
    }

    private async void OnStartupToggled(object sender, RoutedEventArgs e) =>
        await Settings.SetStartsAtSignInAsync(StartupSwitch.IsOn);

    private void OnUseWinClick(object sender, RoutedEventArgs e) => Settings.UseWin = ((CheckBox)sender).IsChecked is true;

    private void OnHotkeyClick(object sender, RoutedEventArgs e) => Settings.BeginRecording();

    private void OnHotkeyKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!Settings.IsRecording)
        {
            return;
        }

        e.Handled = true;
        var modifiers = (IsDown(VirtualKey.Control) ? KeyModifiers.Control : default)
            | (IsDown(VirtualKey.Menu) ? KeyModifiers.Alt : default)
            | (IsDown(VirtualKey.Shift) ? KeyModifiers.Shift : default)
            | (IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows) ? KeyModifiers.Win : default);
        Settings.Record(modifiers, (int)e.Key);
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
                ResultList.SelectedIndex = ViewModel.SelectedIndex;
                break;
            case nameof(SearchViewModel.BusyStatus):
                SearchDots.Status = ViewModel.BusyStatus;
                break;
            case nameof(SearchViewModel.Message):
                var wasHidden = MessageRow.Visibility == Visibility.Collapsed;
                MessageText.Text = ViewModel.Message;
                MessageRow.Visibility = ViewModel.Message.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (wasHidden && ViewModel.Message.Length > 0)
                {
                    Motion.Fade(MessageRow, visible: false, "EmptyFadeDuration", () =>
                        Motion.Fade(MessageRow, visible: true, "EmptyFadeDuration"));
                }

                break;
        }
    }
}
