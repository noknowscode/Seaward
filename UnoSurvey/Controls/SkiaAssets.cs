using SkiaSharp;
using Windows.Storage;

namespace UnoSurvey.Controls;

/// <summary>
/// Typefaces and images the Skia canvases draw with, loaded once from the app package.
/// Canvases subscribe to Loaded and redraw when the assets arrive.
/// </summary>
public static class SkiaAssets
{
    private static Task? _load;

    public static event EventHandler? Loaded;

    public static bool IsLoaded { get; private set; }

    public static SKTypeface Mono { get; private set; } = SKTypeface.Default;
    public static SKTypeface MonoMedium { get; private set; } = SKTypeface.Default;
    public static SKTypeface MonoSemiBold { get; private set; } = SKTypeface.Default;
    public static SKTypeface SansMedium { get; private set; } = SKTypeface.Default;
    public static SKTypeface SansSemiBold { get; private set; } = SKTypeface.Default;
    public static SKBitmap? Echogram { get; private set; }

    public static Task EnsureLoadedAsync() => _load ??= LoadAsync();

    private static async Task LoadAsync()
    {
        Mono = await Typeface("IBMPlexMono_Regular.ttf") ?? Mono;
        MonoMedium = await Typeface("IBMPlexMono_Medium.ttf") ?? MonoMedium;
        MonoSemiBold = await Typeface("IBMPlexMono_SemiBold.ttf") ?? MonoSemiBold;
        SansMedium = await Typeface("IBMPlexSans_Medium.ttf") ?? SansMedium;
        SansSemiBold = await Typeface("IBMPlexSans_SemiBold.ttf") ?? SansSemiBold;
        var png = await Bytes("ms-appx:///Assets/Data/echogram_sl04.png");
        if (png is not null)
        {
            Echogram = SKBitmap.Decode(png);
        }
        IsLoaded = true;
        Loaded?.Invoke(null, EventArgs.Empty);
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

/// <summary>Palette shared by the canvases (mirrors Themes/Tokens.xaml).</summary>
public static class Ink
{
    public static readonly SKColor Paper = SKColor.Parse("#F2EEEA");
    public static readonly SKColor PaperHi = SKColor.Parse("#F8F6F3");
    public static readonly SKColor Ink1 = SKColor.Parse("#1E2422");
    public static readonly SKColor Ink2 = SKColor.Parse("#59605E");
    public static readonly SKColor Ink3 = SKColor.Parse("#8A8F8C");
    public static readonly SKColor Magenta = SKColor.Parse("#A63A72");
    public static readonly SKColor Sea = SKColor.Parse("#255B56");
    public static readonly SKColor Hatch = SKColor.Parse("#CBC5C0");
    public static readonly SKColor GlassInk = SKColor.Parse("#EAF5F1");
    public static readonly SKColor GlassPink = SKColor.Parse("#F08CBC");

    public static readonly SKColor[] SeaRamp =
    [
        SKColor.Parse("#E3EBE8"), SKColor.Parse("#C9DBD6"), SKColor.Parse("#AECBC4"),
        SKColor.Parse("#91B8B0"), SKColor.Parse("#73A39B"), SKColor.Parse("#558C85"),
        SKColor.Parse("#3B746E"), SKColor.Parse("#255B56"), SKColor.Parse("#143F3B"),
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
