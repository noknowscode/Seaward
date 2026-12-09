namespace UnoSurvey.Controls;

/// <summary>Colour key under the section: °C for temperature (Mode 0), dB and the run start for the echogram (Mode 1).</summary>
public sealed partial class SectionLegend : UserControl
{
    public SectionLegend() => InitializeComponent();

    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.Register(nameof(Mode), typeof(int), typeof(SectionLegend), new PropertyMetadata(0));

    public int Mode
    {
        get => (int)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    public static readonly DependencyProperty EchoCaptionProperty =
        DependencyProperty.Register(nameof(EchoCaption), typeof(string), typeof(SectionLegend), new PropertyMetadata(""));

    public string EchoCaption
    {
        get => (string)GetValue(EchoCaptionProperty);
        set => SetValue(EchoCaptionProperty, value);
    }

    public string LowLabel(int mode) => mode == 1 ? "−86" : "−0.5";

    public string HighLabel(int mode) => mode == 1 ? "−30 dB" : "6.3 °C";

    public Visibility ShipKeyVisibility(int mode) => mode == 1 ? Visibility.Collapsed : Visibility.Visible;

    public Visibility CaptionVisibility(int mode) => mode == 1 ? Visibility.Visible : Visibility.Collapsed;
}
