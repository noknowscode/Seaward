namespace UnoSurvey.Presentation;

public sealed partial class WindowsPage : Page
{
    private bool _played;

    public WindowsPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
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
        };
    }
}
