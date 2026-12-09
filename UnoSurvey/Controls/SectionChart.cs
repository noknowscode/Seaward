using System.Globalization;
using System.Runtime.InteropServices;
using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using Windows.Foundation;

namespace UnoSurvey.Controls;

/// <summary>
/// Along-track section for a survey line: the contoured temperature field between casts, or the 38 kHz echogram,
/// over a hatched seabed, with cast stations, planned stations (dotted) and the ship.
/// </summary>
public sealed partial class SectionChart : SKCanvasElement
{
    private const float Ml = 40, Mr = 6, Mt = 24, Mb = 22;

    private SKBitmap? _field;
    private (int W, int H, SurveyLine? Line, bool Night, int Mode) _fieldKey;

    public SectionChart()
    {
        SizeChanged += (_, _) => Invalidate();
        Loaded += (_, _) => SyncTheme();
        ActualThemeChanged += (_, _) => SyncTheme();
        _ = RedrawWhenAssetsLoadAsync();
    }

    private SwInk _ink = SwInk.Day;

    // RenderOverride reads a cached palette; the theme is picked up on load and whenever it changes.
    private void SyncTheme()
    {
        _ink = SwInk.For(ActualTheme);
        Invalidate();
    }

    // A one-shot await holds this canvas only until the shared load finishes; a static event would hold it for the app's life.
    private async Task RedrawWhenAssetsLoadAsync()
    {
        await SkiaAssets.EnsureLoadedAsync();
        Invalidate();
    }

    public static readonly DependencyProperty LineProperty =
        DependencyProperty.Register(nameof(Line), typeof(SurveyLine), typeof(SectionChart),
            new PropertyMetadata(null, (d, _) => ((SectionChart)d).Invalidate()));

    public SurveyLine? Line
    {
        get => (SurveyLine?)GetValue(LineProperty);
        set => SetValue(LineProperty, value);
    }

    /// <summary>0 = temperature, 1 = echogram.</summary>
    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.Register(nameof(Mode), typeof(int), typeof(SectionChart),
            new PropertyMetadata(0, (d, _) => ((SectionChart)d).Invalidate()));

    public int Mode
    {
        get => (int)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    protected override void RenderOverride(SKCanvas canvas, Size area)
    {
        var line = Line;
        var w = (float)area.Width;
        var h = (float)area.Height;
        if (line is null || w < 80 || h < 60)
        {
            return;
        }

        using var ax = new SKFont(SkiaAssets.Mono, 10);
        using var axBold = new SKFont(SkiaAssets.MonoSemiBold, 10);
        using var axPaint = Ink.Fill(_ink.Ink2);
        using var inkPaint = Ink.Fill(_ink.Ink);
        using var plannedPaint = Ink.Fill(_ink.Ink3);

        var pw = w - Ml - Mr;
        var ph = h - Mt - Mb;
        const double from = SectionField.LineFrom, to = SectionField.LineTo;
        var zmax = SectionField.MaxDepth;
        float Sx(double x) => Ml + (float)((x - from) / (to - from)) * pw;
        float Sz(double z) => Mt + (float)(z / zmax) * ph;

        // Depth grid + labels
        using (var grid = Ink.Stroke(_ink.Rule, 1))
        {
            foreach (var z in new[] { 100, 200, 300 })
            {
                canvas.DrawLine(Ml, Sz(z), Ml + pw, Sz(z), grid);
            }
        }
        foreach (var z in new[] { 0, 100, 200, 300 })
        {
            canvas.DrawText(z == 300 ? "300 m" : z.ToString(CultureInfo.InvariantCulture), Ml - 7, Sz(z) + 3.5f, SKTextAlign.Right, ax, axPaint);
        }

        // Seabed polygon
        using var bedBuilder = new SKPathBuilder();
        const int steps = 240;
        for (var i = 0; i <= steps; i++)
        {
            var x = from + (to - from) * i / steps;
            var y = Sz(Math.Min(SectionField.Bathymetry(x), zmax));
            if (i == 0)
            {
                bedBuilder.MoveTo(Sx(x), y);
            }
            else
            {
                bedBuilder.LineTo(Sx(x), y);
            }
        }
        using var bed = bedBuilder.Snapshot();
        bedBuilder.LineTo(Sx(to), Mt + ph);
        bedBuilder.LineTo(Sx(from), Mt + ph);
        bedBuilder.Close();
        using (var below = bedBuilder.Detach())
        {
            canvas.Save();
            canvas.ClipPath(below, SKClipOperation.Intersect, true);
            Ink.Hatch45(canvas, new SKRect(Ml, Mt, Ml + pw, Mt + ph), 6 * MathF.Sqrt(2), _ink.BedHatch);
            canvas.Restore();
        }

        var shipX = Sx(line.ShipNm);
        var scale = (float)Math.Clamp(XamlRoot?.RasterizationScale ?? 1, 1, 2);
        var field = Field(line, (int)(pw * scale), (int)(ph * scale), Mode);
        if (field is not null)
        {
            using var img = SKImage.FromBitmap(field);
            canvas.DrawImage(img, new SKRect(Ml, Mt, Ml + pw, Mt + ph), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
        }

        // Casts: dashed paper rules, labels above
        using (var castRule = Ink.Stroke(_ink.Surface.A(0.75), 1, 2, 3))
        {
            var latest = line.Latest;
            foreach (var c in line.Casts)
            {
                var x = Sx(c.DistanceNm);
                if (Mode == 0)
                {
                    canvas.DrawLine(x, Mt, x, Sz(c.MaxDepth), castRule);
                }
                var isLatest = latest is not null && c.Id == latest.Id;
                canvas.DrawText(c.Id, x, Mt - 10, SKTextAlign.Center, isLatest ? axBold : ax, isLatest ? inkPaint : axPaint);
            }
        }
        using (var planned = Ink.Stroke(_ink.RuleStrong, 1, 1, 3))
        {
            foreach (var p in line.Planned)
            {
                var x = Sx(p.DistanceNm);
                canvas.DrawLine(x, Mt, x, Sz(SectionField.Bathymetry(p.DistanceNm) - 7), planned);
                canvas.DrawText(p.Id, x, Mt - 10, SKTextAlign.Center, ax, plannedPaint);
            }
        }

        // Seabed line
        using (var bedLine = Ink.Stroke(_ink.Ink, 1.2f))
        {
            canvas.DrawPath(bed, bedLine);
        }

        // Ship: rule to the bottom and a downward marker on the surface
        using (var shipRule = Ink.Stroke(_ink.Ink, 1))
        {
            canvas.DrawLine(shipX, Mt, shipX, Sz(SectionField.Bathymetry(line.ShipNm)), shipRule);
        }
        using (var markerBuilder = new SKPathBuilder())
        {
            markerBuilder.MoveTo(shipX, Mt);
            markerBuilder.LineTo(shipX - 5, Mt - 8);
            markerBuilder.LineTo(shipX + 5, Mt - 8);
            markerBuilder.Close();
            using var marker = markerBuilder.Detach();
            using var fill = Ink.Fill(_ink.Ink);
            using var ring = Ink.Stroke(_ink.Surface, 1.25f);
            canvas.DrawPath(marker, ring);
            canvas.DrawPath(marker, fill);
        }

        // Distance axis
        foreach (var x in new[] { 15, 30, 45, 60 })
        {
            // The last label ends at the plot's edge instead of centring on it, so its unit stays inside the canvas.
            canvas.DrawText(x == 60 ? "60 nm" : x.ToString(CultureInfo.InvariantCulture), x == 60 ? Ml + pw : Sx(x), Mt + ph + 15,
                x == 60 ? SKTextAlign.Right : SKTextAlign.Center, ax, axPaint);
        }
    }

    /// <summary>
    /// Banded raster of the section, rebuilt only when the size, the line, the theme or the track changes. Temperature
    /// (mode 0) fills the water between casts; the echogram (mode 1) covers the run so far, line start to the ship, with
    /// Today's scattering model and −86..−30 dB banding under this section's own seabed, so the bottom echo meets the bed line.
    /// </summary>
    private SKBitmap? Field(SurveyLine line, int width, int height, int mode)
    {
        if (width < 2 || height < 2)
        {
            return null;
        }
        if (_field is not null && _fieldKey == (width, height, line, _ink.IsNight, mode))
        {
            return _field;
        }

        var pixels = new int[width * height];
        var colors = _ink.Ramp.Select(c => (c.Alpha << 24) | (c.Blue << 16) | (c.Green << 8) | c.Red).ToArray();
        var casts = line.Casts;
        const double from = SectionField.LineFrom, to = SectionField.LineTo;
        var zmax = SectionField.MaxDepth;
        for (var px = 0; px < width; px++)
        {
            var x = from + (px + 0.5) / width * (to - from);
            if (mode == 1 && x > line.ShipNm)
            {
                break;
            }
            var bed = SectionField.Bathymetry(x);
            var layer = Math.Min(bed - 15, 70 + 22 * Math.Sin(x / 3.1));
            for (var py = 0; py < height; py++)
            {
                var z = (py + 0.5) / height * zmax;
                if (mode == 1)
                {
                    if (z > bed + 2)
                    {
                        break;
                    }
                    pixels[py * width + px] = colors[TodayViews.SvBand(TodayViews.Sv(px, z, bed, layer))];
                    continue;
                }
                var t = SectionField.Interpolated(casts, x, z);
                if (double.IsNaN(t))
                {
                    continue;
                }
                pixels[py * width + px] = colors[SectionField.Band(t)];
            }
        }

        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        Marshal.Copy(pixels, 0, bitmap.GetPixels(), pixels.Length);
        bitmap.NotifyPixelsChanged();
        _field?.Dispose();
        _field = bitmap;
        _fieldKey = (width, height, line, _ink.IsNight, mode);
        return _field;
    }
}
