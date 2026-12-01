namespace UnoSurvey.Presentation;

public sealed partial class AlongPage : Page
{
    private bool _played;

    public AlongPage()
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
