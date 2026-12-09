using System.Runtime.CompilerServices;

namespace UnoSurvey.Services;

/// <summary>
/// Sample ocean along line SL-04 (Lower St. Lawrence estuary in late November):
/// a warm-ish surface layer, the cold intermediate layer near 100 m, and warmer deep water.
/// </summary>
public static class SectionField
{
    /// <summary>The stretch of SL-04 the sections draw, in nautical miles from its start: P-07 to just past M-3.</summary>
    public const double LineFrom = 15, LineTo = 60;

    public const double MaxDepth = 350.0;

    /// <summary>Band edges (°C) for the contoured section; one sea-ramp colour per band.</summary>
    public static readonly double[] Edges = [-0.5, 0.25, 1.0, 1.75, 2.5, 3.25, 4.0, 4.75, 5.5, 6.25];

    /// <summary>Seabed along SL-04: distance (nm) and depth (m), smoothstepped between soundings.</summary>
    private static readonly (double Nm, double Depth)[] Bed =
    [
        (15, 60), (18.2, 80), (21, 95), (24.6, 125), (28, 190), (31, 270), (34, 318), (37.4, 330), (40, 300),
        (43.1, 215), (45.5, 150), (48, 112), (50.5, 118), (53, 128), (55.5, 135), (57.8, 141), (60, 136),
    ];

    public static double Bathymetry(double x)
    {
        for (var i = 1; i < Bed.Length; i++)
        {
            if (x <= Bed[i].Nm)
            {
                var (a, b) = (Bed[i - 1], Bed[i]);
                var k = Math.Clamp((x - a.Nm) / (b.Nm - a.Nm), 0, 1);
                k = k * k * (3 - 2 * k);
                return a.Depth + (b.Depth - a.Depth) * k;
            }
        }
        return Bed[^1].Depth;
    }

    /// <summary>
    /// Late-November temperature (°C) at distance x (nm) and depth z (m): a cooling surface layer, the cold intermediate
    /// layer near 80 m, and warm deep water in the channel below about 175 m.
    /// </summary>
    public static double Temperature(double x, double z)
    {
        var s = 1 / (1 + Math.Exp(-(z - 175) / 28));
        var core = 82 + 10 * Math.Sin(x / 7);
        var cil = 2.9 - 0.25 * (x - 15) / 45 - (3.3 + 0.25 * Math.Sin(x / 4.2)) * Math.Exp(-Math.Pow((z - core) / 36, 2));
        return 5.75 * s + (1 - s) * cil;
    }

    /// <summary>
    /// What the crew can honestly draw: each cast's profile, linearly interpolated between neighbouring casts,
    /// only as deep as the casts reached and only as far as the last cast. NaN = no data.
    /// </summary>
    public static double Interpolated(IReadOnlyList<Cast> casts, double x, double z)
    {
        if (casts.Count == 0 || z > Bathymetry(x) || x > casts[^1].DistanceNm || x < LineFrom)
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
        // Each cast sits on its station, as the night plan's section places them.
        static double Nm(string station) => Voyage.Stations.First(s => s.Name == station).Nm;

        Cast At(string id, int h, int m, QcStatus qc, int? suspect = null)
            => new(id, Nm(id), (int)Math.Floor(SectionField.Bathymetry(Nm(id)) - 7), anchor - new TimeSpan(h, m, 0), qc, suspect);

        var casts = ImmutableList.Create(
            At("P-07", 28, 0, QcStatus.Passed),
            At("P-08", 23, 25, QcStatus.Suspect, 112),
            At("P-09", 17, 45, QcStatus.Awaiting),
            At("P-10", 10, 10, QcStatus.Awaiting),
            At("P-11", 2, 35, QcStatus.Awaiting));
        var planned = ImmutableList.Create(new PlannedCast("P-12", Nm("P-12")), new PlannedCast("P-13", Nm("P-13")));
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
