namespace UnoSurvey.Controls;

/// <summary>
/// A stroked 24-unit line icon (the prototype's icon set), scaled to the control's size.
/// Stroke follows Foreground, so tab and button states recolour it through inheritance.
/// </summary>
public sealed partial class LineIcon : Control
{
    public LineIcon() => DefaultStyleKey = typeof(LineIcon);

    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(nameof(Data), typeof(Geometry), typeof(LineIcon), new PropertyMetadata(null));

    public Geometry? Data
    {
        get => (Geometry?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public static readonly DependencyProperty StrokeThicknessProperty =
        DependencyProperty.Register(nameof(StrokeThickness), typeof(double), typeof(LineIcon), new PropertyMetadata(1.6));

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }
}
