using Microsoft.UI.Xaml.Shapes;

namespace UnoSurvey.Controls;

/// <summary>Run so far in ink, the rest of the line dashed in magenta (planned), with a tick at the ship.</summary>
public sealed partial class LineProgress : Grid
{
    private readonly Rectangle _run = new() { Height = 4, RadiusX = 2, RadiusY = 2, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
    private readonly Line _rest = new() { StrokeThickness = 4, StrokeDashArray = [1.2, 0.8], VerticalAlignment = VerticalAlignment.Center };
    private readonly Rectangle _ship = new() { Width = 2, Height = 14, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };

    public LineProgress()
    {
        Height = 16;
        _run.Fill = (Brush)Application.Current.Resources["InkBrush"];
        _ship.Fill = (Brush)Application.Current.Resources["InkBrush"];
        _rest.Stroke = (Brush)Application.Current.Resources["MagentaLineBrush"];
        Children.Add(_rest);
        Children.Add(_run);
        Children.Add(_ship);
        SizeChanged += (_, _) => Apply();
    }

    public static readonly DependencyProperty ProgressProperty =
        DependencyProperty.Register(nameof(Progress), typeof(double), typeof(LineProgress),
            new PropertyMetadata(0.0, (d, _) => ((LineProgress)d).Apply()));

    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    private void Apply()
    {
        var w = ActualWidth;
        if (w <= 0)
        {
            return;
        }
        var x = Math.Clamp(Progress, 0, 1) * w;
        _run.Width = x;
        _rest.X1 = x + 4;
        _rest.X2 = w;
        _rest.Y1 = _rest.Y2 = 0;
        _ship.Margin = new Thickness(Math.Max(0, x - 1), 0, 0, 0);
    }
}
