using Microsoft.UI.Xaml.Media.Animation;

namespace UnoSurvey.Controls;

/// <summary>
/// Plays a page's entrance storyboard once, the first time its host element loads.
/// With reduced motion the storyboard jumps to its end state.
/// </summary>
public static class Choreography
{
    public static readonly DependencyProperty EntranceProperty =
        DependencyProperty.RegisterAttached("Entrance", typeof(Storyboard), typeof(Choreography),
            new PropertyMetadata(null, OnEntranceChanged));

    public static Storyboard? GetEntrance(DependencyObject element) => (Storyboard?)element.GetValue(EntranceProperty);

    public static void SetEntrance(DependencyObject element, Storyboard? value) => element.SetValue(EntranceProperty, value);

    private static void OnEntranceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FrameworkElement host && e.OldValue is null && e.NewValue is Storyboard)
        {
            host.Loaded += PlayOnce;
        }
    }

    private static void PlayOnce(object sender, RoutedEventArgs e)
    {
        var host = (FrameworkElement)sender;
        host.Loaded -= PlayOnce;
        if (GetEntrance(host) is not { } entrance)
        {
            return;
        }
        entrance.Begin();
        if (Motion.Reduced)
        {
            entrance.SkipToFill();
        }
    }
}
