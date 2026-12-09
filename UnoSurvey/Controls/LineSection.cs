using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using Windows.Foundation;

namespace UnoSurvey.Controls;

/// <summary>
/// Temperature along SL-04, 15–60 nm and 0–350 m: nine contour bands on the sea ramp, softened, under the hatched seabed.
/// The field is the model in <see cref="SectionField"/>; the page lays station buttons and the ship over it.
/// With an <see cref="Echo"/> track it draws the echogram behind the ship instead: 38 kHz backscatter, −86..−30 dB on
/// the same ramp, over the track's bed.
/// </summary>
public sealed partial class LineSection : SKCanvasElement
{
    private const int Nx = 150, Ny = 60;
    private const double Lo = -0.5, Hi = 6.3, Depth = 350;

    private const int EchoRows = 96;
    private const double EchoLo = -86, EchoHi = -30;

    private static SKBitmap? _day, _night;
    private SwInk _ink = SwInk.Day;
    private (EchoTrack Track, bool Night, SKBitmap Bitmap)? _echo;

    public static readonly DependencyProperty EchoProperty = DependencyProperty.Register(
        nameof(Echo), typeof(EchoTrack), typeof(LineSection), new PropertyMetadata(null, (d, _) => ((LineSection)d).Invalidate()));

    /// <summary>The echogram to draw; null draws the temperature section.</summary>
    public EchoTrack? Echo
    {
        get => (EchoTrack?)GetValue(EchoProperty);
        set => SetValue(EchoProperty, value);
    }

    public LineSection()
    {
        SizeChanged += (_, _) => Invalidate();
        Loaded += (_, _) => SyncTheme();
        ActualThemeChanged += (_, _) => SyncTheme();
    }

    private void SyncTheme()
    {
        _ink = SwInk.For(ActualTheme);
        Invalidate();
    }

    protected override void RenderOverride(SKCanvas canvas, Size area)
    {
        var w = (float)area.Width;
        var h = (float)area.Height;
        if (w < 20 || h < 20)
        {
            return;
        }
        var ink = _ink;
        if (Echo is { } echo)
        {
            RenderEcho(canvas, w, h, ink, echo);
            return;
        }
        var field = ink.IsNight ? _night ??= Field(ink) : _day ??= Field(ink);
        using (var paint = new SKPaint { IsAntialias = true })
        using (var image = SKImage.FromBitmap(field))
        {
            canvas.DrawImage(image, new SKRect(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None), paint);
        }

        using var lineBuilder = new SKPathBuilder();
        using var bedBuilder = new SKPathBuilder();
        for (var x = 0f; x <= w + 0.1f; x += 4)
        {
            var nm = SectionField.LineFrom + x / w * (SectionField.LineTo - SectionField.LineFrom);
            var y = (float)(SectionField.Bathymetry(nm) / Depth) * h;
            if (x == 0)
            {
                lineBuilder.MoveTo(x, y);
                bedBuilder.MoveTo(x, y);
            }
            else
            {
                lineBuilder.LineTo(x, y);
                bedBuilder.LineTo(x, y);
            }
        }
        bedBuilder.LineTo(w, h);
        bedBuilder.LineTo(0, h);
        bedBuilder.Close();
        using var line = lineBuilder.Snapshot();
        using var bed = bedBuilder.Snapshot();

        DrawBed(canvas, w, h, ink, line, bed);
    }

    private static void DrawBed(SKCanvas canvas, float w, float h, SwInk ink, SKPath line, SKPath bed)
    {
        using var bedFill = Ink.Fill(ink.Bed);
        canvas.DrawPath(bed, bedFill);
        canvas.Save();
        canvas.ClipPath(bed, antialias: true);
        Ink.Hatch45(canvas, new SKRect(0, 0, w, h), 6 * MathF.Sqrt(2), ink.BedHatch);
        canvas.Restore();
        using var bedLine = Ink.Stroke(ink.Ink, 1.2f);
        canvas.DrawPath(line, bedLine);
    }

    private void RenderEcho(SKCanvas canvas, float w, float h, SwInk ink, EchoTrack echo)
    {
        if (_echo is not { } cached || !ReferenceEquals(cached.Track, echo) || cached.Night != ink.IsNight)
        {
            _echo?.Bitmap.Dispose();
            _echo = (echo, ink.IsNight, EchoField(ink, echo));
        }
        using (var paint = new SKPaint { IsAntialias = true })
        using (var image = SKImage.FromBitmap(_echo.Value.Bitmap))
        {
            canvas.DrawImage(image, new SKRect(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None), paint);
        }

        using var lineBuilder = new SKPathBuilder();
        using var bedBuilder = new SKPathBuilder();
        var n = echo.Bed.Count;
        for (var i = 0; i < n; i++)
        {
            var x = (i + 0.5f) / n * w;
            var y = (float)((echo.Bed[i] + 3) / echo.Range) * h;
            if (i == 0)
            {
                lineBuilder.MoveTo(0, y);
                bedBuilder.MoveTo(0, y);
            }
            lineBuilder.LineTo(x, y);
            bedBuilder.LineTo(x, y);
            if (i == n - 1)
            {
                lineBuilder.LineTo(w, y);
                bedBuilder.LineTo(w, y);
            }
        }
        bedBuilder.LineTo(w, h);
        bedBuilder.LineTo(0, h);
        bedBuilder.Close();
        using var line = lineBuilder.Snapshot();
        using var bed = bedBuilder.Snapshot();
        DrawBed(canvas, w, h, ink, line, bed);
    }

    /// <summary>One pixel per cell, banded like the temperature field: −86..−30 dB in nine steps.</summary>
    private static SKBitmap EchoField(SwInk ink, EchoTrack echo)
    {
        var nx = echo.Bed.Count;
        var bitmap = new SKBitmap(nx, EchoRows, SKColorType.Rgba8888, SKAlphaType.Premul);
        for (var j = 0; j < EchoRows; j++)
        {
            var z = (j + 0.5) / EchoRows * echo.Range;
            for (var i = 0; i < nx; i++)
            {
                var sv = TodayViews.Sv(echo.Seed + i, z, echo.Bed[i], echo.Layer[i]);
                var band = 0;
                for (var k = 1; k < 9; k++)
                {
                    if (sv >= EchoLo + (EchoHi - EchoLo) * k / 9)
                    {
                        band = k;
                    }
                }
                bitmap.SetPixel(i, j, ink.Ramp[band]);
            }
        }
        return bitmap;
    }

    /// <summary>One pixel per cell: the band index is how many of the eight thresholds the cell's temperature reaches.</summary>
    private static SKBitmap Field(SwInk ink)
    {
        var bitmap = new SKBitmap(Nx, Ny, SKColorType.Rgba8888, SKAlphaType.Premul);
        for (var j = 0; j < Ny; j++)
        {
            for (var i = 0; i < Nx; i++)
            {
                var x = SectionField.LineFrom + (SectionField.LineTo - SectionField.LineFrom) * (i + 0.5) / Nx;
                var t = SectionField.Temperature(x, (j + 0.5) / Ny * Depth);
                var band = 0;
                for (var k = 1; k < 9; k++)
                {
                    if (t >= Lo + (Hi - Lo) * k / 9)
                    {
                        band = k;
                    }
                }
                bitmap.SetPixel(i, j, ink.Ramp[band]);
            }
        }
        return bitmap;
    }
}
