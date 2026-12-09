using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using UnoSurvey.Presentation;
using Windows.Foundation;

namespace UnoSurvey.Controls;

/// <summary>A drag in progress over the timeline: how the dragged job fares in each segment, and the one under the pointer.</summary>
public sealed record DragProbe(IImmutableList<SegmentFit> Segments, string HotId)
{
    public SegmentFit? Hot => Segments.FirstOrDefault(s => s.SegmentId == HotId);
}

/// <summary>
/// "Tonight's water": the light row, tide segments, water level, hour ticks, the signal row and the bridge, deck and science
/// lanes, with the now line and the time cursor. One canvas, so a drag or a scrub redraws without rebuilding any list.
/// Rows and sizes are the prototype's (.track): 20 / 196 / 24 / 28 / 34 / 34 / 34.
/// </summary>
public sealed partial class NightTimeline : SKCanvasElement
{
    /// <summary>Room each side of the track for labels centred on its ends. The page offsets the canvas by it.</summary>
    public const float Gutter = 14;

    public const float SunH = 20, ChartH = 196, TicksH = 24, SignalH = 28, LaneH = 34;
    public const float ChartTop = SunH, TicksTop = ChartTop + ChartH, SignalTop = TicksTop + TicksH, BridgeTop = SignalTop + SignalH;
    public const float DeckTop = BridgeTop + LaneH, ScienceTop = DeckTop + LaneH, TotalH = ScienceTop + LaneH;

    private SwInk _ink = SwInk.Day;

    public NightTimeline()
    {
        Height = TotalH;
        SizeChanged += (_, _) => Invalidate();
        Loaded += (_, _) => SyncTheme();
        ActualThemeChanged += (_, _) => SyncTheme();
        _ = RedrawWhenAssetsLoadAsync();
    }

    private void SyncTheme()
    {
        _ink = SwInk.For(ActualTheme);
        Invalidate();
    }

    private async Task RedrawWhenAssetsLoadAsync()
    {
        await SkiaAssets.EnsureLoadedAsync();
        Invalidate();
    }

    public static readonly DependencyProperty SceneProperty = Redraws(nameof(Scene), typeof(TimelineScene), null);
    public static readonly DependencyProperty CursorFractionProperty = Redraws(nameof(CursorFraction), typeof(double), -1d);
    public static readonly DependencyProperty CursorLiveProperty = Redraws(nameof(CursorLive), typeof(bool), false);
    public static readonly DependencyProperty ProbeProperty = Redraws(nameof(Probe), typeof(DragProbe), null);

    private static DependencyProperty Redraws(string name, Type type, object? fallback)
        => DependencyProperty.Register(name, type, typeof(NightTimeline), new PropertyMetadata(fallback, (d, _) => ((NightTimeline)d).Invalidate()));

    public TimelineScene? Scene
    {
        get => (TimelineScene?)GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    public double CursorFraction
    {
        get => (double)GetValue(CursorFractionProperty);
        set => SetValue(CursorFractionProperty, value);
    }

    public bool CursorLive
    {
        get => (bool)GetValue(CursorLiveProperty);
        set => SetValue(CursorLiveProperty, value);
    }

    public DragProbe? Probe
    {
        get => (DragProbe?)GetValue(ProbeProperty);
        set => SetValue(ProbeProperty, value);
    }

    /// <summary>Fraction of the night under an x in this canvas's coordinates.</summary>
    public double FractionAt(double x) => Math.Clamp((x - Gutter) / Math.Max(1, ActualWidth - 2 * Gutter), 0, 1);

    /// <summary>x in this canvas's coordinates for a fraction of the night.</summary>
    public double XAt(double f) => Gutter + f * Math.Max(1, ActualWidth - 2 * Gutter);

    /// <summary>The water's y for a level in metres: 0 m sits 10 px off the chart's floor, 4.6 m at its top band.</summary>
    public static float LevelY(double metres) => ChartTop + (float)(186 - metres / 4.6 * 168);

    protected override void RenderOverride(SKCanvas canvas, Size area)
    {
        var s = Scene;
        var w = (float)area.Width;
        if (s is null || w < 2 * Gutter + 40)
        {
            return;
        }
        var ink = _ink;
        var tw = w - 2 * Gutter;
        float X(double f) => Gutter + (float)f * tw;

        using var small = new SKFont(SkiaAssets.Sans, 11);
        using var label = new SKFont(SkiaAssets.SansMedium, 12);
        using var bold = new SKFont(SkiaAssets.SansSemiBold, 12);
        using var num = new SKFont(SkiaAssets.Mono, 12);
        using var numBold = new SKFont(SkiaAssets.MonoSemiBold, 12);
        using var nowFont = new SKFont(SkiaAssets.MonoSemiBold, 11);

        DrawSun(canvas, s, ink, X, w, small);
        var probe = Probe;
        DrawBands(canvas, s, ink, X, label, probe);

        // Grid every two hours inside the ends.
        using (var grid = Ink.Fill(ink.Rule.A(0.7)))
        {
            foreach (var t in s.Ticks.Skip(1).Take(s.Ticks.Count - 2))
            {
                canvas.DrawRect(MathF.Round(X(t.Left)), ChartTop, 1, ChartH, grid);
            }
        }

        DrawWater(canvas, s, ink, X);
        if (probe?.Hot is { } hot)
        {
            DrawDropTag(canvas, ink, X(hot.Left), X(hot.Left + hot.Width), hot, bold);
        }

        // Hour ticks: the day's name at midnight.
        foreach (var t in s.Ticks)
        {
            var f = t.Day ? numBold : num;
            using var p = Ink.Fill(t.Day ? ink.Ink : ink.Ink2);
            canvas.DrawText(t.Label, X(t.Left), TicksTop + 17, SKTextAlign.Center, f, p);
        }

        DrawLaneRules(canvas, ink, w);
        DrawRams(canvas, s, ink, X, probe);
        DrawChips(canvas, s, ink, X, tw, label, probe);

        if (s.HasNow)
        {
            var x = X(s.NowLeft);
            using var line = Ink.Fill(ink.AmberFill);
            canvas.DrawRect(x - 1, ChartTop, 2, TotalH - ChartTop, line);
            using var dot = Ink.Fill(ink.AmberFill);
            using var ring = Ink.Stroke(ink.Surface, 2);
            var y = LevelY(s.LevelAt(s.NowLeft));
            canvas.DrawCircle(x, y, 5.5f, dot);
            canvas.DrawCircle(x, y, 5.5f, ring);
            Pill(canvas, s.NowText, x, 1, nowFont, ink.AmberFill, SwInk.OnAmber, 6, 17, w, radius: 4);
        }

        var cf = CursorFraction;
        if (cf is >= 0 and <= 1)
        {
            var x = MathF.Round(X(cf)) + 0.5f;
            using var rule = CursorLive ? Ink.Stroke(ink.Ink, 1, 3, 3) : Ink.Stroke(ink.Ink, 1);
            canvas.DrawLine(x, ChartTop, x, TotalH, rule);
            var y = LevelY(s.LevelAt(cf));
            using var bead = Ink.Fill(ink.Surface);
            using var beadRing = Ink.Stroke(ink.Ink, 2);
            canvas.DrawCircle(x, y, 4.5f, bead);
            canvas.DrawCircle(x, y, 4.5f, beadRing);
        }
    }

    // ------------------------------------------------------------ rows

    private static void DrawSun(SKCanvas canvas, TimelineScene s, SwInk ink, Func<double, float> X, float w, SKFont small)
    {
        var strip = new SKRect(X(0), 4, X(1), 14);
        canvas.Save();
        canvas.ClipRoundRect(new SKRoundRect(strip, 4), antialias: true);
        foreach (var shade in s.Sun)
        {
            var r = new SKRect(X(shade.Left), strip.Top, X(shade.Left + shade.Width), strip.Bottom);
            if (shade.Lit)
            {
                using var lit = Ink.Fill(ink.AmberWash);
                canvas.DrawRect(r, lit);
            }
            else if (ink.IsNight)
            {
                using var dark = Ink.Fill(ink.Mast);
                using var edge = Ink.Stroke(ink.Rule, 1);
                canvas.DrawRect(r, dark);
                r.Inflate(-0.5f, -0.5f);
                canvas.DrawRect(r, edge);
            }
            else
            {
                using var dark = Ink.Fill(ink.Ink3.A(0.55));
                canvas.DrawRect(r, dark);
            }
        }
        canvas.Restore();
        Pill(canvas, s.SunriseText, X(s.SunriseLeft), 0, small, ink.Surface, ink.Ink2, 6, 18, w, radius: 4);
    }

    private static void DrawBands(SKCanvas canvas, TimelineScene s, SwInk ink, Func<double, float> X, SKFont label, DragProbe? probe)
    {
        foreach (var b in s.Bands)
        {
            var r = new SKRect(X(b.Left), ChartTop, X(b.Left + b.Width), ChartTop + ChartH);
            if (b.Kind == SegmentKind.Slack)
            {
                using var fill = Ink.Fill(ink.Inset);
                using var edge = Ink.Stroke(ink.RuleStrong, 1, 3, 3);
                canvas.DrawRect(r, fill);
                canvas.DrawLine(r.Left + 0.5f, r.Top, r.Left + 0.5f, r.Bottom, edge);
                canvas.DrawLine(r.Right - 0.5f, r.Top, r.Right - 0.5f, r.Bottom, edge);
            }
            else if (b.Kind == SegmentKind.Front)
            {
                Hatch(canvas, r, ink.PortWash);
                using var edge = Ink.Fill(ink.PortLine);
                canvas.DrawRect(r.Left, r.Top, 1, r.Height, edge);
            }

            var fit = probe?.Segments.FirstOrDefault(f => f.SegmentId == b.SegmentId);
            if (fit is not null)
            {
                if (fit.Fits)
                {
                    using var wash = Ink.Fill(ink.StbdWash);
                    canvas.DrawRect(r, wash);
                }
                else if (fit.Ahead)
                {
                    Hatch(canvas, r, ink.PortWash);
                }
                if (fit.SegmentId == probe!.HotId)
                {
                    using var hot = Ink.Stroke(fit.Fits ? ink.Stbd : ink.Port, 2);
                    var inner = r;
                    inner.Inflate(-1, -1);
                    canvas.DrawRect(inner, hot);
                }
            }

        }

        // Labels after every fill, left to right; one that would run into the label before it drops a line.
        var rowEnds = new float[2] { float.MinValue, float.MinValue };
        foreach (var b in s.Bands.Where(b => b.Tag.Length > 0).OrderBy(b => b.Left))
        {
            float left = X(b.Left), width = X(b.Left + b.Width) - left;
            var text = b.Tag;
            if (label.MeasureText(text) + 12 > width)
            {
                text = text.Split(" · ")[0];
            }
            if (label.MeasureText(text) + 12 > width + 40)
            {
                continue;
            }
            var x = left + 6;
            var row = x >= rowEnds[0] + 8 ? 0 : x >= rowEnds[1] + 8 ? 1 : -1;
            if (row < 0)
            {
                continue;
            }
            rowEnds[row] = x + label.MeasureText(text);
            using var p = Ink.Fill(b.Kind == SegmentKind.Front ? ink.PortInk : ink.Ink2);
            canvas.DrawText(text, x, ChartTop + 18 + row * 15, SKTextAlign.Left, label, p);
        }
    }

    private static void DrawWater(SKCanvas canvas, TimelineScene s, SwInk ink, Func<double, float> X)
    {
        var all = s.Past.Concat(s.Future).GroupBy(p => p.F).Select(g => g.First()).OrderBy(p => p.F).ToList();
        if (all.Count < 2)
        {
            return;
        }
        var floor = ChartTop + ChartH;
        using (var builder = new SKPathBuilder())
        {
            builder.MoveTo(X(all[0].F), floor);
            foreach (var p in all)
            {
                builder.LineTo(X(p.F), LevelY(p.Level));
            }
            builder.LineTo(X(all[^1].F), floor);
            builder.Close();
            using var area = builder.Snapshot();
            using var shader = SKShader.CreateLinearGradient(new SKPoint(0, ChartTop), new SKPoint(0, floor),
                [ink.TideFill.A(0.34), ink.TideFill.A(0.03)], SKShaderTileMode.Clamp);
            using var fill = new SKPaint { Shader = shader, IsAntialias = true, Style = SKPaintStyle.Fill };
            canvas.DrawPath(area, fill);
        }
        Trace(canvas, s.Future, X, Ink.Stroke(ink.Tide, 1.6f, 5, 4));
        Trace(canvas, s.Past, X, Ink.Stroke(ink.TidePast, 2.2f));
    }

    private static void Trace(SKCanvas canvas, IImmutableList<LevelSample> samples, Func<double, float> X, SKPaint paint)
    {
        using (paint)
        {
            if (samples.Count < 2)
            {
                return;
            }
            using var builder = new SKPathBuilder();
            builder.MoveTo(X(samples[0].F), LevelY(samples[0].Level));
            foreach (var p in samples.Skip(1))
            {
                builder.LineTo(X(p.F), LevelY(p.Level));
            }
            using var path = builder.Snapshot();
            canvas.DrawPath(path, paint);
        }
    }

    private static void DrawDropTag(SKCanvas canvas, SwInk ink, float left, float right, SegmentFit hot, SKFont bold)
    {
        var text = hot.DropText;
        var tw = bold.MeasureText(text);
        var cx = (left + right) / 2;
        var r = new SKRect(cx - tw / 2 - 9, ChartTop + ChartH - 10 - 24, cx + tw / 2 + 9, ChartTop + ChartH - 10);
        using var shadow = new SKPaint
        {
            Color = SKColors.Black.A(ink.IsNight ? 0.5 : 0.22),
            IsAntialias = true,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 4),
        };
        var sr = r;
        sr.Offset(0, 3);
        canvas.DrawRoundRect(sr, 12, 12, shadow);
        using var bg = Ink.Fill(hot.Fits ? ink.Stbd : ink.Port);
        canvas.DrawRoundRect(r, 12, 12, bg);
        using var fg = Ink.Fill(hot.Fits ? ink.OnStbd : ink.OnPort);
        canvas.DrawText(text, cx, r.Top + 16.5f, SKTextAlign.Center, bold, fg);
    }

    private static void DrawLaneRules(SKCanvas canvas, SwInk ink, float w)
    {
        using var dashed = Ink.Stroke(ink.Rule, 1, 4, 3);
        canvas.DrawLine(Gutter, BridgeTop - 0.5f, w - Gutter, BridgeTop - 0.5f, dashed);
        using var solid = Ink.Fill(ink.Rule);
        foreach (var bottom in new[] { DeckTop, ScienceTop, TotalH })
        {
            canvas.DrawRect(Gutter, bottom - 1, w - 2 * Gutter, 1, solid);
        }
    }

    // ------------------------------------------------------------ signal row

    private static void DrawRams(SKCanvas canvas, TimelineScene s, SwInk ink, Func<double, float> X, DragProbe? probe)
    {
        var rams = s.Rams.Select(r => (r.Left, r.Width, r.Done, r.Lights, Preview: false)).ToList();
        if (probe?.Hot is { Fits: true } hot)
        {
            rams.Add((hot.StartF, Math.Max(0.013, hot.EndF - hot.StartF), false, s.Rams.LastOrDefault()?.Lights ?? ink.IsNight, true));
        }
        foreach (var (left, width, done, lights, preview) in rams)
        {
            var x0 = X(left);
            var x1 = X(left + width);
            canvas.Save();
            canvas.Translate(x0, SignalTop);
            using var layer = new SKPaint { Color = SKColors.White.A(done ? 0.45 : preview ? 0.9 : 1) };
            canvas.SaveLayer(layer);
            Glyph(canvas, ink, lights);
            var barColor = lights ? SwInk.LightRed.A(0.7) : ink.Shape;
            var barLeft = 16f;
            var barRight = Math.Max(barLeft + 4, x1 - x0);
            using var bar = preview ? Ink.Stroke(barColor, 2, 4, 3) : Ink.Stroke(barColor, 2);
            canvas.DrawLine(barLeft, SignalH / 2, barRight, SignalH / 2, bar);
            canvas.Restore();
            canvas.Restore();
        }
    }

    /// <summary>The mini hoist (12 × 28): ball, diamond, ball by day; red, white, red all-round lights at night.</summary>
    private static void Glyph(SKCanvas canvas, SwInk ink, bool lights)
    {
        using var halyard = Ink.Stroke(ink.Halyard, 1);
        canvas.DrawLine(6, 0, 6, 28, halyard);
        if (!lights)
        {
            using var shape = Ink.Fill(ink.Shape);
            canvas.DrawCircle(6, 4, 2.7f, shape);
            using var builder = new SKPathBuilder();
            builder.MoveTo(6, 8.6f);
            builder.LineTo(8.7f, 14);
            builder.LineTo(6, 19.4f);
            builder.LineTo(3.3f, 14);
            builder.Close();
            using var diamond = builder.Snapshot();
            canvas.DrawPath(diamond, shape);
            canvas.DrawCircle(6, 24, 2.7f, shape);
            return;
        }
        foreach (var (y, c) in new[] { (4f, SwInk.LightRed), (14f, SwInk.LightWhite), (24f, SwInk.LightRed) })
        {
            using var glow = Ink.Fill(c.A(0.28));
            using var core = Ink.Fill(c);
            canvas.DrawCircle(6, y, 4.4f, glow);
            canvas.DrawCircle(6, y, 2.2f, core);
        }
    }

    // ------------------------------------------------------------ lanes

    private static void DrawChips(SKCanvas canvas, TimelineScene s, SwInk ink, Func<double, float> X, float tw, SKFont label, DragProbe? probe)
    {
        foreach (var lane in new[] { Lane.Bridge, Lane.Deck, Lane.Science })
        {
            var top = lane switch { Lane.Bridge => BridgeTop, Lane.Deck => DeckTop, _ => ScienceTop };
            if (lane == Lane.Deck && probe?.Hot is { Fits: true } hot)
            {
                var slot = new SKRect(X(hot.StartF), top + 4, X(hot.EndF), top + 30);
                using var wash = Ink.Fill(ink.StbdWash);
                using var dash = Ink.Stroke(ink.Stbd, 1.5f, 4, 3);
                canvas.DrawRoundRect(slot, 4, 4, wash);
                slot.Inflate(-0.75f, -0.75f);
                canvas.DrawRoundRect(slot, 4, 4, dash);
            }

            var chips = s.Chips.Where(c => c.Lane == lane).OrderBy(c => c.Left).ToList();
            for (var i = 0; i < chips.Count; i++)
            {
                var c = chips[i];
                var x0 = X(c.Left);
                var x1 = Math.Max(x0 + 6, X(c.Left + c.Width));
                var next = i + 1 < chips.Count ? X(chips[i + 1].Left) : X(1);
                DrawChip(canvas, ink, lane, c, new SKRect(x0, top + 5, x1, top + 29), next - x1, label);
            }
        }
    }

    private static void DrawChip(SKCanvas canvas, SwInk ink, Lane lane, LaneChip c, SKRect r, float gap, SKFont font)
    {
        var bridge = lane == Lane.Bridge;
        var (fill, edge, text, dashed, ringed) = c.Tone switch
        {
            ChipTone.Now => (ink.AmberWash, ink.AmberFill, ink.AmberInk, false, false),
            ChipTone.Done => (bridge ? SKColors.Transparent : ink.Inset, ink.Rule, ink.Ink3, bridge, false),
            _ => bridge ? (SKColors.Transparent, ink.RuleStrong, ink.Ink2, true, false) : (ink.Inset, ink.Ink, ink.Ink, false, true),
        };

        using (var bg = Ink.Fill(fill))
        {
            canvas.DrawRoundRect(r, 4, 4, bg);
        }
        var stroke = r;
        stroke.Inflate(ringed ? -1f : -0.5f, ringed ? -1f : -0.5f);
        using (var border = dashed ? Ink.Stroke(edge, 1, 3, 2) : Ink.Stroke(edge, ringed ? 2 : 1))
        {
            canvas.DrawRoundRect(stroke, 4, 4, border);
        }

        var isNow = c.Tone == ChipTone.Now;
        var check = c.Tone == ChipTone.Done && lane == Lane.Deck;
        var pad = isNow ? 26f : check ? 31f : 14f;
        var quiet = c.Tone == ChipTone.Done;
        string? inside = null, beside = null;
        if (font.MeasureText(c.LongLabel) + pad <= r.Width)
        {
            inside = c.LongLabel;
        }
        else if (c.ShortLabel.Length > 0 && font.MeasureText(c.ShortLabel) + pad <= r.Width)
        {
            inside = c.ShortLabel;
        }
        else if (!quiet && font.MeasureText(c.LongLabel) + 10 <= gap)
        {
            beside = c.LongLabel;
        }
        else if (!quiet && c.ShortLabel.Length > 0 && font.MeasureText(c.ShortLabel) + 10 <= gap)
        {
            beside = c.ShortLabel;
        }

        var weightFont = bridge && c.Tone != ChipTone.Now ? Regular(font) : font;
        try
        {
            if (inside is not null)
            {
                var lead = isNow ? 12f : check ? 17f : 0f;
                var width = weightFont.MeasureText(inside) + lead;
                var x = r.MidX - width / 2;
                if (isNow)
                {
                    using var pulse = Ink.Fill(ink.AmberFill);
                    canvas.DrawCircle(x + 3.5f, r.MidY, 3.5f, pulse);
                }
                if (check)
                {
                    Check(canvas, x, r.MidY, ink.Ink3);
                }
                using var p = Ink.Fill(text);
                canvas.DrawText(inside, x + lead, r.MidY + 4.2f, SKTextAlign.Left, weightFont, p);
            }
            else if (isNow)
            {
                using var pulse = Ink.Fill(ink.AmberFill);
                canvas.DrawCircle(r.MidX, r.MidY, 3.5f, pulse);
            }
            else if (check)
            {
                // The prototype keeps the done mark on a chip too short for its label, clipped to the chip.
                canvas.Save();
                canvas.ClipRect(r);
                Check(canvas, r.MidX - 6, r.MidY, ink.Ink3);
                canvas.Restore();
            }
            if (beside is not null)
            {
                using var p = Ink.Fill(isNow ? ink.AmberInk : ink.Ink2);
                canvas.DrawText(beside, r.Right + 5, r.MidY + 4.2f, SKTextAlign.Left, weightFont, p);
            }
        }
        finally
        {
            if (!ReferenceEquals(weightFont, font))
            {
                weightFont.Dispose();
            }
        }
    }

    private static SKFont Regular(SKFont like) => new(SkiaAssets.Sans, like.Size);

    private static void Check(SKCanvas canvas, float x, float midY, SKColor color)
    {
        using var p = Ink.Stroke(color, 1.6f);
        p.StrokeCap = SKStrokeCap.Round;
        using var builder = new SKPathBuilder();
        builder.MoveTo(x + 1.5f, midY);
        builder.LineTo(x + 4.5f, midY + 3);
        builder.LineTo(x + 10.5f, midY - 3);
        using var path = builder.Snapshot();
        canvas.DrawPath(path, p);
    }

    // ------------------------------------------------------------ helpers

    /// <summary>The prototype's 135° stripes: 2 px of colour every 6 px across the stripe.</summary>
    private static void Hatch(SKCanvas canvas, SKRect r, SKColor color)
    {
        canvas.Save();
        canvas.ClipRect(r);
        using var p = Ink.Stroke(color, 2);
        var step = 6 * MathF.Sqrt(2);
        for (var x = r.Left - r.Height; x < r.Right; x += step)
        {
            canvas.DrawLine(x, r.Bottom, x + r.Height, r.Top, p);
        }
        canvas.Restore();
    }

    /// <summary>A small label on a rounded fill, centred on x and kept inside the canvas.</summary>
    private static void Pill(SKCanvas canvas, string text, float cx, float top, SKFont font, SKColor fill, SKColor ink, float padX, float height, float width, float radius)
    {
        var tw = font.MeasureText(text);
        var half = tw / 2 + padX;
        cx = Math.Clamp(cx, half, width - half);
        var r = new SKRect(cx - half, top, cx + half, top + height);
        using var bg = Ink.Fill(fill);
        canvas.DrawRoundRect(r, radius, radius, bg);
        using var fg = Ink.Fill(ink);
        canvas.DrawText(text, cx, top + height / 2 + font.Size * 0.36f, SKTextAlign.Center, font, fg);
    }
}
