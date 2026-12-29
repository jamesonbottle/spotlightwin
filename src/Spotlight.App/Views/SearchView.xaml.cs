using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Spotlight.App.Styles;
using Spotlight.App.ViewModels;
using Windows.System;
using Windows.UI.Core;

namespace Spotlight.App.Views;

public sealed partial class SearchView : UserControl
{
    public SearchView(SearchViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        ViewModel.PropertyChanged += OnViewModelChanged;
        // Focus asked for before the first layout is lost.
        Loaded += (_, _) => FocusQuery();
        ResultList.ContainerContentChanging += (_, args) => Motion.AnimateRow(args.ItemContainer);
    }

    public event EventHandler? QuitRequested;

    public event EventHandler? HideRequested;

    public SearchViewModel ViewModel { get; }

    public void FocusQuery() => QueryBox.Focus(FocusState.Programmatic);

    public void Clear() => QueryBox.Text = string.Empty;

    private void OnTextChanged(object sender, TextChangedEventArgs e) => ViewModel.Query = QueryBox.Text;

    private async void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(CoreVirtualKeyStates.Down);
        var command = KeyMap.Find(e.Key, control);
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
