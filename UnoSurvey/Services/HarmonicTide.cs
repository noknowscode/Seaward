namespace UnoSurvey.Services;

/// <summary>
/// Offline tide model for Rimouski: five main constituents around mean water level.
/// Amplitudes follow the station's published ranges; phases are fixed to a reference epoch,
/// so the shape and range are right but times can drift from the real tide. Labelled "Tide model" in the UI.
/// </summary>
public static class HarmonicTide
{
    private const double MeanLevel = 2.45;

    // (amplitude m, speed °/h, phase °)
    private static readonly (double A, double Speed, double Phase)[] Constituents =
    [
        (1.33, 28.9841042, 112.0), // M2
        (0.42, 30.0000000, 148.0), // S2
        (0.27, 28.4397295, 86.0),  // N2
        (0.23, 15.0410686, 198.0), // K1
        (0.20, 13.9430356, 172.0), // O1
    ];

    private static readonly DateTimeOffset Epoch = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static double Level(DateTimeOffset t)
    {
        var hours = (t - Epoch).TotalHours;
        var h = MeanLevel;
        foreach (var (a, speed, phase) in Constituents)
        {
            h += a * Math.Cos((speed * hours - phase) * Math.PI / 180.0);
        }
        return h;
    }

    public static IImmutableList<TidePoint> Series(DateTimeOffset from, DateTimeOffset to, TimeSpan step)
    {
        var list = ImmutableList.CreateBuilder<TidePoint>();
        for (var t = from; t <= to; t += step)
        {
            list.Add(new TidePoint(t, Level(t)));
        }
        return list.ToImmutable();
    }

    /// <summary>Local maxima and minima of a sampled series, refined to the minute.</summary>
    public static IImmutableList<TideExtreme> Extremes(IReadOnlyList<TidePoint> series)
    {
        var list = ImmutableList.CreateBuilder<TideExtreme>();
        for (var i = 1; i < series.Count - 1; i++)
        {
            var (p, c, n) = (series[i - 1].Level, series[i].Level, series[i + 1].Level);
            if (c > p && c >= n)
            {
                list.Add(new TideExtreme(series[i].Time, c, TideKind.High));
            }
            else if (c < p && c <= n)
            {
                list.Add(new TideExtreme(series[i].Time, c, TideKind.Low));
            }
        }
        return list.ToImmutable();
    }

    public static TideSeries Build(DateTimeOffset now, DateTimeOffset from, DateTimeOffset to)
    {
        var predicted = Series(from, to, TimeSpan.FromMinutes(10));
        // Extremes reach past the chart span (like the live hilo request) so jobs after the front still find their slack.
        var fine = Series(from.AddHours(-7), to.AddHours(7), TimeSpan.FromMinutes(1));
        return new TideSeries(
            "Rimouski",
            ImmutableList<TidePoint>.Empty,
            predicted,
            Extremes(fine),
            TideSource.Model,
            now);
    }
}
