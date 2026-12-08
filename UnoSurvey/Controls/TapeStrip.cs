using System.Globalization;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace UnoSurvey.Controls;

/// <summary>
/// The engraved compass card unrolled, −180° … 540°, built once from XAML shapes and moved by its parent's transform.
/// XAML (not Skia) because the card is far wider than the window and slides under a clip.
/// </summary>
public sealed partial class TapeStrip : Canvas
{
    public const int D0 = -180;
    public const int D1 = 540;

    private double _builtPpd = double.NaN;
    private double _builtHeight = double.NaN;
    private double _builtCts = double.NaN;

    public double PixelsPerDegree { get; private set; } = 8;

    public double CourseToSteer { get; set; } = 63;

    public double XOf(double degrees) => (degrees - D0) * PixelsPerDegree;

    public void Configure(double pixelsPerDegree, double height)
    {
        PixelsPerDegree = pixelsPerDegree;
        Width = (D1 - D0) * pixelsPerDegree;
        Height = height;
        Build();
    }

    public void Build()
    {
        if (_builtPpd == PixelsPerDegree && _builtHeight == Height && _builtCts == CourseToSteer)
        {
            return;
        }
        _builtPpd = PixelsPerDegree;
        _builtHeight = Height;
        _builtCts = CourseToSteer;
        Children.Clear();

        var px = PixelsPerDegree;
        var h = Height;
        var compact = px < 7;
        var baseY = h - (compact ? 8 : 9);
        var (major, mid, minor) = compact ? (12.0, 8.0, 4.0) : (14.0, 9.0, 5.0);

        var minorG = new PathGeometry();
        var midG = new PathGeometry();
        var majorG = new PathGeometry();
        for (var d = D0; d <= D1; d++)
        {
            var x = Math.Round((d - D0) * px) + 0.5;
            var (len, g) = d % 10 == 0 ? (major, majorG) : d % 5 == 0 ? (mid, midG) : (minor, minorG);
            var figure = new PathFigure { StartPoint = new Point(x, baseY), IsClosed = false };
            figure.Segments.Add(new LineSegment { Point = new Point(x, baseY - len) });
            g.Figures.Add(figure);
        }
        Children.Add(Ticks(minorG, 0.28));
        Children.Add(Ticks(midG, 0.5));
        Children.Add(Ticks(majorG, 0.9));

        var mono = (FontFamily)Application.Current.Resources["PlexMono"];
        var monoStrong = (FontFamily)Application.Current.Resources["PlexMonoSemiBold"];
        var labelTop = baseY - major - (compact ? 19 : 21);
        for (var d = D0; d <= D1; d += 15)
        {
            var n = ((d % 360) + 360) % 360;
            var name = n switch { 0 => "N", 90 => "E", 180 => "S", 270 => "W", _ => null };
            var label = new TextBlock
            {
                Text = name ?? n.ToString("000", CultureInfo.InvariantCulture),
                FontFamily = name is null ? mono : monoStrong,
                FontSize = compact ? 10 : 10.5,
                Foreground = new SolidColorBrush(name is null ? Color.FromArgb(158, 0xEA, 0xF5, 0xF1) : Color.FromArgb(255, 0xEA, 0xF5, 0xF1)),
                Width = 40,
                TextAlignment = TextAlignment.Center,
                IsHitTestVisible = false,
            };
            SetLeft(label, (d - D0) * px - 20);
            SetTop(label, labelTop);
            Children.Add(label);
        }

        // Course to steer: magenta caret under the card, on every turn of the strip
        for (var c = CourseToSteer - 360; c <= D1; c += 360)
        {
            if (c < D0)
            {
                continue;
            }
            var x = (c - D0) * px;
            var caret = new Path
            {
                Data = Triangle(x, baseY + 1.5),
                Stroke = (Brush)Application.Current.Resources["GlassPinkOnDarkBrush"],
                StrokeThickness = 1.25,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false,
            };
            Children.Add(caret);
        }
    }

    private static Path Ticks(Geometry g, double alpha) => new()
    {
        Data = g,
        Stroke = new SolidColorBrush(Color.FromArgb((byte)(alpha * 255), 0xEA, 0xF5, 0xF1)),
        StrokeThickness = 1,
        IsHitTestVisible = false,
    };

    private static PathGeometry Triangle(double x, double top)
    {
        var figure = new PathFigure { StartPoint = new Point(x, top), IsClosed = true };
        figure.Segments.Add(new LineSegment { Point = new Point(x - 4.5, top + 6.5) });
        figure.Segments.Add(new LineSegment { Point = new Point(x + 4.5, top + 6.5) });
        var g = new PathGeometry();
        g.Figures.Add(figure);
        return g;
    }
}
