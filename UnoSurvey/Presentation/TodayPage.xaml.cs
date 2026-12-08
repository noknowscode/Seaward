using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace UnoSurvey.Presentation;

public sealed partial class TodayPage : Page
{
    public TodayPage()
    {
        InitializeComponent();

        // Ctrl+K focuses the search field, as the key hint says. Moving keyboard focus is view behaviour with no
        // XAML or Toolkit equivalent, so it stays here.
        var focusSearch = new KeyboardAccelerator { Key = VirtualKey.K, Modifiers = VirtualKeyModifiers.Control };
        focusSearch.Invoked += (_, e) => e.Handled = SearchBox.Focus(FocusState.Keyboard);
        KeyboardAccelerators.Add(focusSearch);
        KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
    }
}
