namespace UnoSurvey.Tests;

/// <summary>The prototype's day: 12:15 on 30 Nov 2026, Eastern, with Rimouski extremes around it.</summary>
internal static class Fixtures
{
    public static readonly TimeSpan Est = TimeSpan.FromHours(-5);

    public static DateTimeOffset At(int day, int hour, int minute) => new(2026, 11, day, hour, minute, 0, Est);

    public static readonly DateTimeOffset Anchor = At(30, 12, 15);

    public static readonly IImmutableList<TideExtreme> Extremes = ImmutableList.Create(
        new TideExtreme(At(30, 8, 42), 0.62, TideKind.Low),
        new TideExtreme(At(30, 14, 54), 3.92, TideKind.High),
        new TideExtreme(At(30, 21, 6), 0.71, TideKind.Low),
        new TideExtreme(new DateTimeOffset(2026, 12, 1, 3, 18, 0, Est), 3.70, TideKind.High),
        new TideExtreme(new DateTimeOffset(2026, 12, 1, 9, 27, 0, Est), 0.58, TideKind.Low),
        new TideExtreme(new DateTimeOffset(2026, 12, 1, 15, 40, 0, Est), 3.85, TideKind.High));

    public static TideSeries Series(DateTimeOffset now)
    {
        var (from, to) = TideService.Span(now);
        return HarmonicTide.Build(now, from, to) with { Extremes = Extremes };
    }
}
