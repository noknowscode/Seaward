using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using Windows.Foundation;

namespace UnoSurvey.Controls;

/// <summary>
/// The live cast on Today: temperature against depth at the station, from the surface to the deepest point reached,
/// a dashed line on to the cast's full depth, the rosette, and a mark at each bottle depth (filled once fired).
/// Drawn at the prototype's scale: −0.6..6 °C across, the cast depth down the full height.
/// </summary>
public sealed partial class CastProfile : SKCanvasElement
{
    private const double TempLo = -0.6, TempSpan = 6.6;

    private SwInk _ink = SwInk.Day;

    public static readonly DependencyProperty TraceProperty = DependencyProperty.Register(
        nameof(Trace), typeof(CastTrace), typeof(CastProfile), new PropertyMetadata(null, (d, _) => ((CastProfile)d).Invalidate()));

    public CastTrace? Trace
    {
        get => (CastTrace?)GetValue(TraceProperty);
        set => SetValue(TraceProperty, value);
    }

    public CastProfile()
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
        var trace = Trace;
        if (w < 20 || h < 40 || trace is null || trace.MaxDepth <= 0)
        {
            return;
        }
        var ink = _ink;
        var top = 8f;
        var floor = h - 8f;
        float Y(double z) => top + (float)(z / trace.MaxDepth) * (floor - top);
        float X(double z) => 6 + (float)((SectionField.Temperature(trace.Nm, z) - TempLo) / TempSpan) * (w - 18);

        using (var grid = Ink.Stroke(ink.Rule, 1))
        {
            foreach (var k in new[] { 0.25f, 0.5f, 0.75f })
            {
                var y = MathF.Round(top + k * (floor - top)) + 0.5f;
                canvas.DrawLine(0, y, w, y, grid);
            }
        }

        if (trace.Reached > 0)
        {
            using var b = new SKPathBuilder();
            b.MoveTo(X(0), Y(0));
            for (var z = 2.0; z < trace.Reached; z += 2)
            {
                b.LineTo(X(z), Y(z));
            }
            b.LineTo(X(trace.Reached), Y(trace.Reached));
            using var path = b.Snapshot();
            using var stroke = Ink.Stroke(ink.Tide, 2);
            canvas.DrawPath(path, stroke);
        }
        if (trace.Reached < trace.MaxDepth)
        {
            using var dash = Ink.Stroke(ink.RuleStrong, 1, 2, 3);
            var x = X(trace.Reached);
            canvas.DrawLine(x, Y(trace.Reached), x, floor, dash);
        }

        // Bottle marks on the right edge: filled once fired, deepest first.
        for (var i = 0; i < trace.Bottles.Count; i++)
        {
            var y = Y(trace.Bottles[i]);
            using var b = new SKPathBuilder();
            b.MoveTo(w - 6, y);
            b.LineTo(w - 12, y - 3.5f);
            b.LineTo(w - 12, y + 3.5f);
            b.Close();
            using var mark = b.Snapshot();
            using var fill = Ink.Fill(i < trace.Fired ? ink.Ink2 : ink.RuleStrong);
            canvas.DrawPath(mark, fill);
        }

        var rx = X(trace.Depth);
        var ry = Y(trace.Depth);
        using (var ring = Ink.Stroke(ink.Surface, 2))
        using (var ros = Ink.Fill(ink.AmberFill))
        {
            canvas.DrawCircle(rx, ry, 5, ros);
            canvas.DrawCircle(rx, ry, 5, ring);
        }
    }
}
