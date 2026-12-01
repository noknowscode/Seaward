using System.Runtime.CompilerServices;

namespace UnoSurvey.Services;

/// <summary>
/// Sample ocean along line SL-04 (Lower St. Lawrence estuary in late November):
/// a warm-ish surface layer, the cold intermediate layer near 100 m, and warmer deep water.
/// </summary>
public static class SectionField
{
    public const double LineLengthNm = 62.0;
    public const double MaxDepth = 340.0;

    /// <summary>Band edges (°C) for the contoured section; one sea-ramp colour per band.</summary>
    public static readonly double[] Edges = [-0.5, 0.25, 1.0, 1.75, 2.5, 3.25, 4.0, 4.75, 5.5, 6.25];

    public static double Bathymetry(double x)
        => 62 + 268 * Math.Exp(-Math.Pow((x - 27.5) / 15.5, 2)) + 6 * Math.Sin(x / 2.3) + 4 * Math.Sin(x / 0.9);

    public static double Temperature(double x, double z)
    {
        var mld = 34 + 9 * Math.Sin(x / 9.0);
        var ts = 3.25 - 0.018 * x;
        var zc = 96 + 9 * Math.Cos(x / 7.0);
        var tmin = 0.22 + 0.55 * (x / 40.0);
        var tdeep = 5.35 + 0.15 * Math.Sin(x / 11);
        if (z <= zc)
        {
            return tmin + (ts - tmin) * (1 - Smooth(mld, zc, z));
        }
        return tmin + (tdeep - tmin) * Smooth(zc + 25, 255, z);
    }

    private static double Smooth(double a, double b, double x)
    {
        var t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>
    /// What the crew can honestly draw: each cast's profile, linearly interpolated between neighbouring casts,
    /// only as deep as the casts reached and only as far as the last cast. NaN = no data.
    /// </summary>
    public static double Interpolated(IReadOnlyList<Cast> casts, double x, double z)
    {
        if (casts.Count == 0 || z > Bathymetry(x) || x > casts[^1].DistanceNm || x < 0)
        {
            return double.NaN;
        }
        Cast? left = null, right = null;
        foreach (var c in casts)
        {
            if (c.MaxDepth + 6 < z)
            {
                continue;
            }
            if (c.DistanceNm <= x)
            {
                left = c;
            }
            else if (right is null)
            {
                right = c;
            }
        }
        if (left is null && right is null)
        {
            return double.NaN;
        }
        if (left is not null && right is not null)
        {
            var w = (x - left.DistanceNm) / (right.DistanceNm - left.DistanceNm);
            return (1 - w) * Temperature(left.DistanceNm, z) + w * Temperature(right.DistanceNm, z);
        }
        var only = left ?? right!;
        return Temperature(only.DistanceNm, z);
    }

    public static int Band(double t)
    {
        for (var i = 1; i < Edges.Length; i++)
        {
            if (t < Edges[i])
            {
                return i - 1;
            }
        }
        return Edges.Length - 2;
    }
}

public interface ISurveyService
{
    ValueTask<SurveyLine> GetLineAsync(CancellationToken ct);

    /// <summary>When the 38 kHz echogram on the bundled image starts.</summary>
    DateTimeOffset EchogramStart { get; }
}

/// <summary>Line SL-04 with five casts back and two planned, timed relative to the session start.</summary>
public sealed class SurveyService(IClock clock) : ISurveyService
{
    private SurveyLine? _line;

    public DateTimeOffset EchogramStart => clock.SessionStart - new TimeSpan(28, 35, 0);

    public ValueTask<SurveyLine> GetLineAsync(CancellationToken ct)
    {
        _line ??= Build(clock.SessionStart);
        return ValueTask.FromResult(_line);
    }

    public static SurveyLine Build(DateTimeOffset anchor)
    {
        Cast At(string id, double x, int h, int m, QcStatus qc, int? suspect = null)
            => new(id, x, (int)Math.Floor(SectionField.Bathymetry(x) - 7), anchor - new TimeSpan(h, m, 0), qc, suspect);

        var casts = ImmutableList.Create(
            At("P-07", 0.8, 28, 0, QcStatus.Passed),
            At("P-08", 9.6, 23, 25, QcStatus.Suspect, 112),
            At("P-09", 19.2, 17, 45, QcStatus.Awaiting),
            At("P-10", 28.8, 10, 10, QcStatus.Awaiting),
            At("P-11", 38.4, 2, 35, QcStatus.Awaiting));
        var planned = ImmutableList.Create(new PlannedCast("P-12", 48.0), new PlannedCast("P-13", 57.6));
        return new SurveyLine("SL-04", 61.9, 43.1, casts, planned);
    }
}

public interface IHeadingService
{
    /// <summary>Gyro heading and bridge instruments, one reading every 1.2 s.</summary>
    IAsyncEnumerable<NavReading> Readings(CancellationToken ct);
}

/// <summary>Sample gyro: the ship holds 063° with a slow swell-driven sway.</summary>
public sealed class HeadingService(IClock clock) : IHeadingService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(1200);

    public async IAsyncEnumerable<NavReading> Readings([EnumeratorCancellation] CancellationToken ct)
    {
        var start = DateTimeOffset.UtcNow;
        while (!ct.IsCancellationRequested)
        {
            var t = (DateTimeOffset.UtcNow - start).TotalSeconds;
            yield return Sample(t, clock.Now);
            try
            {
                await Task.Delay(Interval, ct);
            }
            catch (OperationCanceledException)
            {
                yield break;
            }
        }
    }

    public static NavReading Sample(double t, DateTimeOffset now)
    {
        var heading = 62.4
            + 1.6 * Math.Sin(2 * Math.PI * t / 9.3)
            + 0.7 * Math.Sin(2 * Math.PI * t / 3.7 + 1)
            + 0.25 * Math.Sin(2 * Math.PI * t / 1.9 + 2);
        var sog = 3.1 + 0.08 * Math.Sin(2 * Math.PI * t / 23);
        var depth = Math.Round(SectionField.Bathymetry(43.1) + 1.2 * Math.Sin(2 * Math.PI * t / 31));
        return new NavReading(now, heading, 63, sog, depth, "SW", 18);
    }
}
