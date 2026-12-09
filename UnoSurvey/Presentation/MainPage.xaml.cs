using Uno.Toolkit.UI;

namespace UnoSurvey.Presentation;

public sealed partial class MainPage : Page
{
    public MainPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Apply(AppTheme);
    }

    public static readonly DependencyProperty AppThemeProperty =
        DependencyProperty.Register(nameof(AppTheme), typeof(ElementTheme), typeof(MainPage),
            new PropertyMetadata(ElementTheme.Default, (d, e) => ((MainPage)d).Apply((ElementTheme)e.NewValue)));

    /// <summary>
    /// The theme the rail's switch resolves to (Auto follows the sun at the ship). The model decides; the view applies it
    /// app-wide, because only the view has a XamlRoot.
    /// </summary>
    public ElementTheme AppTheme
    {
        get => (ElementTheme)GetValue(AppThemeProperty);
        set => SetValue(AppThemeProperty, value);
    }

    private void Apply(ElementTheme theme)
    {
        if (theme != ElementTheme.Default && XamlRoot is { } root)
        {
            SystemThemeHelper.SetApplicationTheme(root, theme);
        }
    }
}
