using System.Globalization;
using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using Windows.Foundation;

namespace UnoSurvey.Controls;

/// <summary>
/// Working-windows chart: observed and predicted water level, slack bands, the weather-limited band,
/// the now marker and the plan's jobs as magenta tags under the axis.
/// </summary>
public sealed partial class TideChart : SKCanvasElement
{
    private const float Ml = 26, Mr = 6, Mt = 22;

    public TideChart()
    {
        SizeChanged += (_, _) => Invalidate();
        Loaded += (_, _) => SyncTheme();
        ActualThemeChanged += (_, _) => SyncTheme();
        _ = RedrawWhenAssetsLoadAsync();
    }

    private ChartInk _ink = ChartInk.Light;

    // RenderOverride reads a cached palette; the theme is picked up on load and whenever it changes.
    private void SyncTheme()
    {
        _ink = ChartInk.For(ActualTheme);
        Invalidate();
    }

    // A one-shot await holds this canvas only until the shared load finishes; a static event would hold it for the app's life.
    private async Task RedrawWhenAssetsLoadAsync()
    {
        await SkiaAssets.EnsureLoadedAsync();
        Invalidate();
    }

    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(nameof(Data), typeof(TideChartData), typeof(TideChart),
            new PropertyMetadata(null, (d, _) => ((TideChart)d).Invalidate()));

    public TideChartData? Data
    {
        get => (TideChartData?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    protected override void RenderOverride(SKCanvas canvas, Size area)
    {
        var d = Data;
        var w = (float)area.Width;
        var h = (float)area.Height;
        if (d is null || w < 80 || h < 80)
        {
            return;
        }

        using var ax = new SKFont(SkiaAssets.Mono, 10);
        using var axBold = new SKFont(SkiaAssets.MonoSemiBold, 10);
        using var label = new SKFont(SkiaAssets.SansSemiBold, 11);
        using var labelMute = new SKFont(SkiaAssets.SansMedium, 11);
        using var chipFont = new SKFont(SkiaAssets.MonoSemiBold, 10);

        var pw = w - Ml - Mr;
        var span = (d.To - d.From).TotalHours;
        float X(DateTimeOffset t) => Ml + (float)((t - d.From).TotalHours / span) * pw;

        // Plan tags: drop to the next row when a tag would touch its neighbour (up to three rows).
        var tags = new List<(PlanEvent E, float X, int Row)>();
        var last = new[] { -99f, -99f, -99f };
        foreach (var e in d.Events.Where(e => !e.Logged && e.Time >= d.From && e.Time <= d.To))
        {
            var x = X(e.Time);
            var row = Array.FindIndex(last, l => x - l >= 32);
            if (row < 0)
            {
                row = Array.IndexOf(last, last.Min());
            }
            last[row] = x;
            tags.Add((e, x, row));
        }
        var rows = tags.Count == 0 ? 1 : tags.Max(t => t.Row) + 1;
        var below = 14 + 18 * (rows - 1) + 24 + 6;
        var ph = Math.Max(60, h - Mt - below);
        var lane = Mt + ph;
        var axisY = lane + 14 + 18 * (rows - 1) + 24;

        var maxLevel = Math.Max(4.6, d.Series.Predicted.Concat(d.Series.Observed).Select(p => p.Level).DefaultIfEmpty(0).Max() + 0.3);
        var minLevel = Math.Min(0, d.Series.Predicted.Concat(d.Series.Observed).Select(p => p.Level).DefaultIfEmpty(0).Min() - 0.2);
        float Y(double m) => Mt + (float)(1 - (m - minLevel) / (maxLevel - minLevel)) * ph;

        var plot = new SKRect(Ml, Mt, Ml + pw, lane);

        // Grid and level labels
        using (var grid = Ink.Stroke(_ink.Ink1.A(0.08), 1))
        using (var axPaint = Ink.Fill(_ink.Ink2))
        {
            foreach (var m in new[] { 0, 2, 4 })
            {
                if (m > maxLevel)
                {
                    continue;
                }
                canvas.DrawLine(Ml, Y(m), Ml + pw, Y(m), grid);
                canvas.DrawText(m == 4 ? "4 m" : m.ToString(CultureInfo.InvariantCulture), Ml - 7, Y(m) + 3.5f, SKTextAlign.Right, ax, axPaint);
            }
        }

        // Weather-limited band: hatched
        var fx0 = Math.Max(Ml, X(d.Front.Start));
        var fx1 = Math.Min(Ml + pw, X(d.Front.End));
        if (fx1 > fx0)
        {
            canvas.Save();
            canvas.ClipRect(new SKRect(fx0, Mt, fx1, lane));
            Ink.Hatch45(canvas, new SKRect(fx0, Mt, fx1, lane), 5, _ink.WeatherHatch);
            canvas.Restore();
            Ink.HaloText(canvas, $"{d.Front.Direction} {d.Front.Wind}", (fx0 + fx1) / 2, Mt - 9, SKTextAlign.Center, labelMute, _ink.Ink2, _ink.Surface);
        }

        // Slack bands
        using (var slack = Ink.Fill(_ink.Marine.A(0.10)))
        {
            foreach (var win in d.Windows.Where(x => x.Kind is WindowKind.HighSlack or WindowKind.LowSlack))
            {
                var a = Math.Max(Ml, X(win.Start));
                var b = Math.Min(Ml + pw, X(win.End));
                if (b > a)
                {
                    canvas.DrawRoundRect(new SKRect(a, Mt, b, lane), 2, 2, slack);
                }
            }
        }

        // Midnight and hour labels (every 4 h)
        using (var midnight = Ink.Stroke(_ink.Ink1.A(0.14), 1, 2, 3))
        using (var axPaint = Ink.Fill(_ink.Ink2))
        using (var axInk = Ink.Fill(_ink.Ink1))
        {
            var t = new DateTimeOffset(d.From.Year, d.From.Month, d.From.Day, d.From.Hour, 0, 0, d.From.Offset);
            while (t.Hour % 4 != 0)
            {
                t = t.AddHours(1);
            }
            if (t - d.From < TimeSpan.FromMinutes(60))
            {
                t = t.AddHours(4);
            }
            for (; t <= d.To.AddMinutes(-45); t = t.AddHours(4))
            {
                var x = X(t);
                if (t.Hour == 0)
                {
                    canvas.DrawLine(x, Mt, x, lane, midnight);
                    canvas.DrawText(t.ToString("ddd", CultureInfo.InvariantCulture), x, axisY, SKTextAlign.Center, axBold, axInk);
                }
                else
                {
                    canvas.DrawText(t.Hour.ToString("00", CultureInfo.InvariantCulture), x, axisY, SKTextAlign.Center, ax, axPaint);
                }
            }
        }
        using (var axis = Ink.Stroke(_ink.Ink1.A(0.22), 1))
        {
            canvas.DrawLine(Ml, lane, Ml + pw, lane, axis);
        }

        // Predicted: gradient fill + dashed line
        var predicted = d.Series.Predicted.Where(p => p.Time >= d.From.AddMinutes(-20) && p.Time <= d.To.AddMinutes(20)).ToList();
        canvas.Save();
        canvas.ClipRect(plot);
        if (predicted.Count > 1)
        {
            using var builder = new SKPathBuilder();
            builder.MoveTo(X(predicted[0].Time), Y(predicted[0].Level));
            foreach (var p in predicted.Skip(1))
            {
                builder.LineTo(X(p.Time), Y(p.Level));
            }
            using var line = builder.Snapshot();
            builder.LineTo(X(predicted[^1].Time), lane);
            builder.LineTo(X(predicted[0].Time), lane);
            builder.Close();
            using var area0 = builder.Detach();
            using var fill = new SKPaint
            {
                IsAntialias = true,
                Shader = SKShader.CreateLinearGradient(new SKPoint(0, Mt), new SKPoint(0, lane),
                    [_ink.Marine.A(0.32), _ink.Marine.A(0.03)], null, SKShaderTileMode.Clamp),
            };
            canvas.DrawPath(area0, fill);
            using var dashed = Ink.Stroke(_ink.Ink2, 1.25f, 3, 3);
            canvas.DrawPath(line, dashed);
        }

        // Observed: solid ink up to now
        var nowLevel = LevelAt(d, d.Now);
        var observed = d.Series.Observed.Where(p => p.Time >= d.From && p.Time <= d.Now).ToList();
        if (observed.Count > 1)
        {
            using var builder = new SKPathBuilder();
            builder.MoveTo(X(observed[0].Time), Y(observed[0].Level));
            foreach (var p in observed.Skip(1))
            {
                builder.LineTo(X(p.Time), Y(p.Level));
            }
            builder.LineTo(X(d.Now), Y(nowLevel));
            using var obs = builder.Detach();
            using var solid = Ink.Stroke(_ink.Ink1, 2.25f);
            solid.StrokeCap = SKStrokeCap.Round;
            canvas.DrawPath(obs, solid);
        }
        canvas.Restore();

        // Now marker
        var nx = X(d.Now);
        if (nx >= Ml && nx <= Ml + pw)
        {
            using var nowLine = Ink.Stroke(_ink.Ink1, 1);
            canvas.DrawLine(nx, Mt - 2, nx, lane, nowLine);
            using var dotFill = Ink.Fill(_ink.Ink1);
            using var dotRing = Ink.Stroke(_ink.Surface, 2);
            canvas.DrawCircle(nx, Y(nowLevel), 4, dotFill);
            canvas.DrawCircle(nx, Y(nowLevel), 4, dotRing);
            Ink.HaloText(canvas, "Now", nx, Mt - 9, SKTextAlign.Center, label, _ink.Ink1, _ink.Surface);
        }

        // Next high water label
        var hw = d.Series.Extremes.FirstOrDefault(e => e.Kind == TideKind.High && e.Time > d.Now && e.Time < d.To);
        if (hw is not null)
        {
            var hx = X(hw.Time);
            var text = $"HW {hw.Time:HH:mm}";
            var tw = label.MeasureText(text);
            var tx = Math.Min(hx + 7, Ml + pw - tw - 2);
            Ink.HaloText(canvas, text, tx, Y(hw.Level) - 4, SKTextAlign.Left, label, _ink.Ink1, _ink.Surface);
        }

        // Plan tags
        foreach (var (e, x, row) in tags)
        {
            var done = d.Done.Contains(e.Id);
            var color = done ? _ink.Magenta.A(0.38) : _ink.Magenta;
            var cy = lane + 14 + 18 * row;
            using var stem = Ink.Stroke(color, 1);
            canvas.DrawLine(x, lane, x, cy - 7, stem);
            var tw = Math.Max(24, chipFont.MeasureText(e.Id) + 10);
            using var chip = Ink.Fill(color);
            canvas.DrawRoundRect(new SKRect(x - tw / 2, cy - 7.5f, x + tw / 2, cy + 7.5f), 4, 4, chip);
            using var chipInk = Ink.Fill(_ink.OnMagenta);
            canvas.DrawText(e.Id, x, cy + 3.6f, SKTextAlign.Center, chipFont, chipInk);
        }
    }

    private static double LevelAt(TideChartData d, DateTimeOffset t)
    {
        var obs = d.Series.Observed.LastOrDefault(p => p.Time <= t);
        if (obs is not null && t - obs.Time < TimeSpan.FromMinutes(20))
        {
            return obs.Level;
        }
        var pts = d.Series.Predicted;
        for (var i = 1; i < pts.Count; i++)
        {
            if (pts[i].Time >= t)
            {
                var a = pts[i - 1];
                var b = pts[i];
                var f = (t - a.Time).TotalMinutes / Math.Max(1, (b.Time - a.Time).TotalMinutes);
                return a.Level + (b.Level - a.Level) * f;
            }
        }
        return pts.Count > 0 ? pts[^1].Level : 0;
    }
}
