namespace UnoSurvey.Controls;

/// <summary>Colour key under the section: °C for temperature, dB and the run start for the echogram.</summary>
public sealed partial class SectionLegend : UserControl
{
    public SectionLegend() => InitializeComponent();

    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.Register(nameof(Mode), typeof(int), typeof(SectionLegend),
            new PropertyMetadata(0, (d, _) => ((SectionLegend)d).Apply()));

    public int Mode
    {
        get => (int)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    public static readonly DependencyProperty EchoCaptionProperty =
        DependencyProperty.Register(nameof(EchoCaption), typeof(string), typeof(SectionLegend),
            new PropertyMetadata("", (d, _) => ((SectionLegend)d).Apply()));

    public string EchoCaption
    {
        get => (string)GetValue(EchoCaptionProperty);
        set => SetValue(EchoCaptionProperty, value);
    }

    private void Apply()
    {
        var echo = Mode == 1;
        Low.Text = echo ? "−80" : "−0.5";
        High.Text = echo ? "−30 dB" : "6.3 °C";
        Between.Visibility = echo ? Visibility.Collapsed : Visibility.Visible;
        Caption.Visibility = echo ? Visibility.Visible : Visibility.Collapsed;
        Caption.Text = EchoCaption;
    }
}
