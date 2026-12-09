using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using Windows.Foundation;

namespace UnoSurvey.Controls;

/// <summary>
/// Temperature along SL-04, 15–60 nm and 0–350 m: nine contour bands on the sea ramp, softened, under the hatched seabed.
/// The field is the model in <see cref="SectionField"/>; the page lays station buttons and the ship over it.
/// </summary>
public sealed partial class LineSection : SKCanvasElement
{
    private const int Nx = 150, Ny = 60;
    private const double Lo = -0.5, Hi = 6.3, Depth = 350;

    private static SKBitmap? _day, _night;
    private SwInk _ink = SwInk.Day;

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

        using var bedFill = Ink.Fill(ink.Bed);
        canvas.DrawPath(bed, bedFill);
        canvas.Save();
        canvas.ClipPath(bed, antialias: true);
        Ink.Hatch45(canvas, new SKRect(0, 0, w, h), 6 * MathF.Sqrt(2), ink.BedHatch);
        canvas.Restore();
        using var bedLine = Ink.Stroke(ink.Ink, 1.2f);
        canvas.DrawPath(line, bedLine);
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
