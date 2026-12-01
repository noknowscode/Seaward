namespace UnoSurvey.Presentation;

public sealed partial class MainPage : Page
{
    public MainPage()
    {
        InitializeComponent();
        Motion.Changed += (_, _) => SyncMotionSwitches();
    }

    // Platform glue: the motion preference is app-wide UI state, not domain state.
    private void OnReduceMotionToggled(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleSwitch toggle)
        {
            Motion.Reduced = toggle.IsOn;
        }
    }

    private void SyncMotionSwitches()
    {
        if (ReduceMotionWide.IsOn != Motion.Reduced)
        {
            ReduceMotionWide.IsOn = Motion.Reduced;
        }
        if (ReduceMotionNarrow.IsOn != Motion.Reduced)
        {
            ReduceMotionNarrow.IsOn = Motion.Reduced;
        }
    }
}
