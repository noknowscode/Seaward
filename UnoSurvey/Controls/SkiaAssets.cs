using SkiaSharp;
using Windows.Storage;

namespace UnoSurvey.Controls;

/// <summary>
/// Typefaces and images the Skia canvases draw with, loaded once from the app package.
/// Canvases await <see cref="EnsureLoadedAsync"/> and redraw when the assets arrive.
/// </summary>
public static class SkiaAssets
{
    private static Task? _load;

    public static SKTypeface Sans { get; private set; } = SKTypeface.Default;
    public static SKTypeface Mono { get; private set; } = SKTypeface.Default;
    public static SKTypeface MonoMedium { get; private set; } = SKTypeface.Default;
    public static SKTypeface MonoSemiBold { get; private set; } = SKTypeface.Default;
    public static SKTypeface SansMedium { get; private set; } = SKTypeface.Default;
    public static SKTypeface SansSemiBold { get; private set; } = SKTypeface.Default;
    public static SKBitmap? Echogram { get; private set; }

    public static Task EnsureLoadedAsync() => _load ??= LoadAsync();

    private static async Task LoadAsync()
    {
        // Static Atkinson cuts: Skia draws only a variable font's default instance.
        Sans = await Typeface("AtkinsonHyperlegibleNext_Regular.ttf") ?? Sans;
        SansMedium = await Typeface("AtkinsonHyperlegibleNext_SemiBold.ttf") ?? SansMedium;
        SansSemiBold = await Typeface("AtkinsonHyperlegibleNext_Bold.ttf") ?? SansSemiBold;
        Mono = await Typeface("AtkinsonHyperlegibleMono_Regular.ttf") ?? Mono;
        MonoMedium = await Typeface("AtkinsonHyperlegibleMono_Medium.ttf") ?? MonoMedium;
        MonoSemiBold = await Typeface("AtkinsonHyperlegibleMono_SemiBold.ttf") ?? MonoSemiBold;
        var png = await Bytes("ms-appx:///Assets/Data/echogram_sl04.png");
        if (png is not null)
        {
            Echogram = SKBitmap.Decode(png);
        }
    }

    private static async Task<SKTypeface?> Typeface(string file)
    {
        var bytes = await Bytes($"ms-appx:///Assets/Fonts/{file}");
        return bytes is null ? null : SKTypeface.FromData(SKData.CreateCopy(bytes));
    }

    private static async Task<byte[]?> Bytes(string uri)
    {
        try
        {
            var file = await StorageFile.GetFileFromApplicationUriAsync(new Uri(uri));
            using var stream = await file.OpenStreamForReadAsync();
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            return memory.ToArray();
        }
        catch (Exception)
        {
            return null;
        }
    }
}

/// <summary>
/// Chart colours per theme. Mirrors the roles in Themes/ColorPaletteOverride.xaml: Surface is the label halo,
/// Ink1/Ink2 are OnSurface/OnSurfaceVariant, Magenta is Secondary (planned). Marine is the charts' own blue (water level,
/// slack bands); it appears nowhere else in the app.
/// </summary>
public sealed record ChartInk(
    SKColor Surface,
    SKColor Ink1,
    SKColor Ink2,
    SKColor Magenta,
    SKColor OnMagenta,
    SKColor Marine,
    SKColor WeatherHatch,
    SKColor SeabedHatch)
{
    public static readonly ChartInk Light = new(
        SKColor.Parse("#F8F6F3"), SKColor.Parse("#1E2422"), SKColor.Parse("#59605E"),
        SKColor.Parse("#A63A72"), SKColors.White, SKColor.Parse("#1F4E8C"),
        SKColor.Parse("#CBC5C0"), SKColor.Parse("#CFC9C4"));

    public static readonly ChartInk Dark = new(
        SKColor.Parse("#191E1C"), SKColor.Parse("#E4E9E6"), SKColor.Parse("#A1AAA6"),
        SKColor.Parse("#E487B6"), SKColor.Parse("#2B0E1D"), SKColor.Parse("#6FA3DD"),
        SKColor.Parse("#3B4440"), SKColor.Parse("#3B4440"));

    public static ChartInk For(ElementTheme theme) => theme == ElementTheme.Dark ? Dark : Light;
}

/// <summary>Drawing helpers and the theme-invariant data ramp shared by the canvases.</summary>
public static class Ink
{
    /// <summary>Marine blue ramp for the section field, pale surface water to deep water.</summary>
    public static readonly SKColor[] MarineRamp =
    [
        SKColor.Parse("#E5EDF6"), SKColor.Parse("#C9DAEC"), SKColor.Parse("#A9C3E0"),
        SKColor.Parse("#86A9D2"), SKColor.Parse("#6390C3"), SKColor.Parse("#4576B0"),
        SKColor.Parse("#2E5E98"), SKColor.Parse("#1F4A7F"), SKColor.Parse("#133461"),
    ];

    public static SKColor A(this SKColor c, double alpha) => c.WithAlpha((byte)Math.Clamp(alpha * 255, 0, 255));

    public static SKPaint Stroke(SKColor c, float width, params float[] dash)
    {
        var p = new SKPaint { Color = c, StrokeWidth = width, Style = SKPaintStyle.Stroke, IsAntialias = true, StrokeCap = SKStrokeCap.Butt, StrokeJoin = SKStrokeJoin.Round };
        if (dash.Length > 0)
        {
            p.PathEffect = SKPathEffect.CreateDash(dash, 0);
        }
        return p;
    }

    public static SKPaint Fill(SKColor c) => new() { Color = c, Style = SKPaintStyle.Fill, IsAntialias = true };

    /// <summary>Text with a paper halo, the chart's label treatment.</summary>
    public static void HaloText(SKCanvas canvas, string text, float x, float y, SKTextAlign align, SKFont font, SKColor color, SKColor halo)
    {
        using var stroke = new SKPaint { Color = halo, Style = SKPaintStyle.Stroke, StrokeWidth = 3, StrokeJoin = SKStrokeJoin.Round, IsAntialias = true };
        using var fill = Fill(color);
        canvas.DrawText(text, x, y, align, font, stroke);
        canvas.DrawText(text, x, y, align, font, fill);
    }

    /// <summary>45° hatch inside the current clip.</summary>
    public static void Hatch45(SKCanvas canvas, SKRect r, float spacing, SKColor color)
    {
        using var p = Stroke(color, 1);
        for (var x = r.Left - r.Height; x < r.Right; x += spacing)
        {
            canvas.DrawLine(x, r.Bottom, x + r.Height, r.Top, p);
        }
    }
}
