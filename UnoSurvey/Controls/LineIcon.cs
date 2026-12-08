namespace UnoSurvey.Controls;

/// <summary>
/// A stroked 24-unit line icon from the app's icon set (Themes/Icons.xaml), scaled to the control's size.
/// Set Glyph to a keyed path string. Stroke follows Foreground, so tab and button states recolour it.
/// </summary>
public sealed partial class LineIcon : Control
{
    public LineIcon() => DefaultStyleKey = typeof(LineIcon);

    public static readonly DependencyProperty GlyphProperty =
        DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(LineIcon),
            new PropertyMetadata(null, (d, e) => ((LineIcon)d).Data = e.NewValue is string s && s.Length > 0 ? (Geometry)s : null));

    /// <summary>Path markup, e.g. {StaticResource IconSearch}.</summary>
    public string? Glyph
    {
        get => (string?)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(nameof(Data), typeof(Geometry), typeof(LineIcon), new PropertyMetadata(null));

    /// <summary>The parsed geometry the template draws.</summary>
    public Geometry? Data
    {
        get => (Geometry?)GetValue(DataProperty);
        private set => SetValue(DataProperty, value);
    }

    public static readonly DependencyProperty StrokeThicknessProperty =
        DependencyProperty.Register(nameof(StrokeThickness), typeof(double), typeof(LineIcon), new PropertyMetadata(1.6));

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }
}
