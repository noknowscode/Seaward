using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace UnoSurvey.Presentation;

public sealed partial class TodayPage : Page
{
    private bool _played;

    public TodayPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;

        // Ctrl+K focuses the search field, as the key hint says.
        var focusSearch = new KeyboardAccelerator { Key = VirtualKey.K, Modifiers = VirtualKeyModifiers.Control };
        focusSearch.Invoked += (_, e) =>
        {
            e.Handled = SearchBox.Focus(FocusState.Keyboard);
        };
        KeyboardAccelerators.Add(focusSearch);
        KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
    }

    // Platform glue: the entrance choreography is pure view motion.
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_played)
        {
            return;
        }
        _played = true;
        Entrance.Begin();
        if (Motion.Reduced)
        {
            Entrance.SkipToFill();
        }
    }
}
