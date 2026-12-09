using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace UnoSurvey.Presentation;

public sealed partial class TodayPage : Page
{
    private bool _searchFocused;

    public TodayPage()
    {
        InitializeComponent();

        // Ctrl+K focuses the search field, as the key hint says. Moving keyboard focus is view behaviour with no
        // XAML or Toolkit equivalent, so it stays here.
        var focusSearch = new KeyboardAccelerator { Key = VirtualKey.K, Modifiers = VirtualKeyModifiers.Control };
        focusSearch.Invoked += (_, e) => e.Handled = SearchBox.Focus(FocusState.Keyboard);
        KeyboardAccelerators.Add(focusSearch);
        KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;

        // Fold the search field to its icon and key hint while it is idle at the compact widths (SearchStates).
        // Focus is view state, so the choice is made here; the widths stay in the XAML triggers.
        WidthStates.CurrentStateChanged += (_, _) => UpdateSearch();
        SearchBox.GotFocus += (_, _) => { _searchFocused = true; UpdateSearch(); };
        SearchBox.LostFocus += (_, _) => { _searchFocused = false; UpdateSearch(); };
        SearchBox.TextChanged += (_, _) => UpdateSearch();
        Loaded += (_, _) => UpdateSearch();
    }

    private void UpdateSearch()
    {
        var compact = WidthStates.CurrentState?.Name is "Compact" or "Medium";
        var idle = !_searchFocused && string.IsNullOrEmpty(SearchBox.Text);
        var state = !compact ? "SearchOpen" : idle ? "SearchFolded" : "SearchBare";
        VisualStateManager.GoToState(this, state, useTransitions: false);
    }
}
