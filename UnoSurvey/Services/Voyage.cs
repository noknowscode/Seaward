using System.Globalization;

namespace UnoSurvey.Services;

// One voyage for every page: RV Laurentide, leg 2, line SL-04 off Rimouski, on the live clock.
// A 24 h cycle starts at 18:00 on plan day D (the date of now − 6 h): the night's work (18:00 → 12:00),
// then an afternoon that re-runs P-09 to P-11 and brings the ship back to P-11 for the next evening.
// The night's station queue (P-12, P-13, M-3) is placed by the user; earlier nights use their first fits.

public enum Lane { Bridge, Deck, Science }

public enum SegmentKind { Open, Slack, Front }

public enum Light { Dark, Twilight, Daylight }

public enum ActivityState { Planned, Now, Done }

/// <summary>What a station job needs from the water, the weather and the light.</summary>
public sealed record Needs(bool Slack, int Wind, bool Daylight = false, bool StartOnly = false);

/// <summary>A station job waiting for a working window.</summary>
public sealed partial record StationJob(
    string Id,
    string Title,
    string Short,
    string Station,
    double Nm,
    int Minutes,
    string Depth,
    int NotBefore,
    Needs Needs,
    string Sub,
    string Gear,
    string Crew,
    string Note,
    string? TravelFrom = null,
    int Travel = 0,
    int CastDepth = 0,
    int[]? Bottles = null)
{
    public bool IsCast => CastDepth > 0;
}

/// <summary>Something on the voyage timeline: the fixed program, transits and placed station jobs.</summary>
public sealed partial record Activity(
    string Id,
    string Title,
    string Short,
    string Station,
    Lane Lane,
    DateTimeOffset Start,
    int Minutes,
    string Sub = "",
    string? JobId = null,
    double? ToNm = null,
    int CastDepth = 0,
    int[]? Bottles = null,
    bool Placed = false)
{
    public DateTimeOffset End => Start.AddMinutes(Minutes);

    public ActivityState StateAt(DateTimeOffset now)
        => End <= now ? ActivityState.Done : Start <= now ? ActivityState.Now : ActivityState.Planned;

    /// <summary>Deck work flies the restricted-in-ability-to-manoeuvre signal.</summary>
    public bool IsRestricted => Lane == Lane.Deck;

    public bool IsCast => CastDepth > 0;

    /// <summary>"CTD and rosette at P-12"; transits and program items read as they are.</summary>
    public string LongTitle => Lane == Lane.Deck && Station.Length > 0 && !Title.Contains(Station, StringComparison.Ordinal)
        ? $"{Title} at {Station}"
        : Title;
}

/// <summary>A stretch of the night with one tide state and one wind: open water, slack, or the front.</summary>
public sealed partial record Segment(string Id, DateTimeOffset Start, DateTimeOffset End, SegmentKind Kind, string Label, string WindDir, int Wind)
{
    /// <summary>"Front" from "Front · NW 25–30 kn".</summary>
    public string ShortLabel => Label.Split(" · ")[0];

    public bool Contains(DateTimeOffset t) => t >= Start && t < End;
}

/// <summary>A station job placed on one night.</summary>
public sealed record Placement(string JobId, DateTimeOffset Night, DateTimeOffset Start);

public sealed record FitResult(bool Fits, DateTimeOffset Start, DateTimeOffset End, string Reason, string Warning)
{
    public static FitResult No(string reason) => new(false, default, default, reason, "");

    public bool HasWarning => Warning.Length > 0;
}

public sealed record FitOption(Segment Segment, FitResult Fit);

public sealed record Watch(string Name, string Hours, int From, int To);

/// <summary>One night's frame: span, segments, light and the work fixed before any placing.</summary>
public sealed record VoyageNight(
    DateTimeOffset Start,
    DateTimeOffset Now,
    DateTimeOffset Sunrise,
    WeatherFront Front,
    IImmutableList<Segment> Segments,
    IImmutableList<Activity> Program)
{
    public const int SpanMinutes = 1080;

    public DateTimeOffset End => Start.AddMinutes(SpanMinutes);

    /// <summary>Science 1 hands over to Science 2 at 02:00.</summary>
    public DateTimeOffset WatchChange => Start.AddHours(8);

    public Segment SegmentAt(DateTimeOffset t)
        => Segments.FirstOrDefault(s => s.Contains(t)) ?? (t < Start ? Segments[0] : Segments[^1]);

    /// <summary>0..1 across the night's span, clamped.</summary>
    public double Fraction(DateTimeOffset t) => Math.Clamp((t - Start).TotalMinutes / SpanMinutes, 0, 1);

    public DateTimeOffset At(double fraction) => Start.AddMinutes(Math.Clamp(fraction, 0, 1) * SpanMinutes);

    public bool IsNowInside => Now >= Start && Now < End;
}

/// <summary>The whole timeline around now: last night's cycle and the current one.</summary>
public sealed record VoyageState(
    DateTimeOffset Now,
    VoyageNight Night,
    VoyageNight Previous,
    IImmutableList<Activity> Activities,
    IImmutableList<string> Queue,
    IImmutableList<Placement> Placed)
{
    public Activity? Current(Lane lane) => Activities.FirstOrDefault(a => a.Lane == lane && a.StateAt(Now) == ActivityState.Now);

    public Activity? NextDeck => Activities.FirstOrDefault(a => a.Lane == Lane.Deck && a.Start >= Now);

    public IEnumerable<Activity> NightPlan => Activities.Where(a => a.End > Night.Start && a.Start < Night.End);
}

public static class Voyage
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public const double Latitude = 48.45;
    public const double Longitude = -68.52;

    /// <summary>Stations on SL-04, nautical miles along the line.</summary>
    public static readonly IReadOnlyList<(string Name, double Nm)> Stations =
    [
        ("P-07", 18.2), ("P-08", 24.6), ("P-09", 31.0), ("P-10", 37.4), ("P-11", 43.1), ("P-12", 48.0), ("P-13", 53.0), ("M-3", 57.8),
    ];

    public static double StationNm(string name) => Stations.FirstOrDefault(s => s.Name == name).Nm;

    public static readonly IReadOnlyList<Watch> Watches =
    [
        new("Bridge A", "20–00", 120, 360),
        new("Bridge B", "00–04", 360, 600),
        new("Bridge C", "04–08", 600, 840),
        new("Deck B", "00–04", 360, 600),
        new("Science 1", "18–02", 0, 480),
        new("Science 2", "02–10", 480, 960),
    ];

    /// <summary>Tonight's station queue, in the order "Place all" tries them. NotBefore is minutes from 18:00; −1 = sunrise.</summary>
    public static readonly IReadOnlyList<StationJob> Jobs =
    [
        new("ctd12", "CTD and rosette", "P-12 CTD", "P-12", 48.0, 45, "105 m", 270, new Needs(Slack: true, Wind: 25),
            "To 105 m · 12 bottles",
            "SBE 911plus, 12 × 10 L Niskin bottles", "Deck watch B (2), science watch on duty",
            "Bottles at 100, 50, 25, 10 and 2 m. Hold 2 min at each depth.",
            CastDepth: 105, Bottles: [100, 50, 25, 10, 2]),
        new("net12", "Plankton net", "P-12 net", "P-12", 48.0, 30, "0–100 m", 270, new Needs(Slack: false, Wind: 30),
            "Bongo, 0–100 m",
            "Bongo net, 333 µm, flowmeter", "Deck watch (2), one scientist",
            "Vertical haul at 0.5 m/s. Rinse the cod end into a labelled jar."),
        new("ctd13", "CTD cast", "P-13 CTD", "P-13", 53.0, 50, "120 m", 400, new Needs(Slack: true, Wind: 25),
            "To 120 m · bottles at 120 and 5 m",
            "SBE 911plus, 6 bottles", "Deck watch (2), science watch on duty",
            "One hour of steaming from P-12. Fire bottles at 120 and 5 m only.",
            TravelFrom: "P-12", Travel: 60, CastDepth: 120, Bottles: [120, 5]),
        new("m3", "Recover mooring M-3", "M-3 recovery", "M-3", 57.8, 120, "138 m", -1,
            new Needs(Slack: true, Wind: 20, Daylight: true, StartOnly: true),
            "Release fires at slack · bosun leads",
            "Acoustic release deck unit, A-frame, grapnel", "All deck hands, bosun leads",
            "Release must fire at slack. The ADCP has been logging since 12 November.",
            TravelFrom: "P-13", Travel: 20),
    ];

    public static StationJob Job(string id) => Jobs.First(j => j.Id == id);

    // ------------------------------------------------------------ time frame

    /// <summary>Plan day: the date of now − 6 h, so the small hours belong to the night that started the evening before.</summary>
    public static DateTimeOffset PlanDay(DateTimeOffset now)
    {
        var shifted = now.AddHours(-6);
        return new DateTimeOffset(shifted.Year, shifted.Month, shifted.Day, 0, 0, 0, now.Offset);
    }

    public static DateTimeOffset NightStart(DateTimeOffset now) => PlanDay(now).AddHours(18);

    /// <summary>NW 25–30 kn from 03:30 to 07:00 of each night.</summary>
    public static WeatherFront Front(DateTimeOffset nightStart)
        => new(nightStart.AddMinutes(570), nightStart.AddMinutes(780), "NW", "25–30 kn");

    /// <summary>Forecast wind: veers SW → W → NW with the front, then backs and eases. Minutes from 18:00.</summary>
    public static (string Dir, int Knots) Wind(DateTimeOffset nightStart, DateTimeOffset t)
    {
        var m = ((t - nightStart).TotalMinutes % 1440 + 1440) % 1440;
        return m switch
        {
            < 85 => ("SW", 15),
            < 175 => ("SW", 14),
            < 455 => ("W", 16),
            < 550 => ("W", 18),
            < 570 => ("NW", 22),
            < 780 => ("NW", 28),
            < 830 => ("NW", 19),
            < 930 => ("NW", 15),
            < 1260 => ("W", 13),
            _ => ("SW", 14),
        };
    }

    public static string WindTrend(DateTimeOffset nightStart, DateTimeOffset t)
    {
        var now = Wind(nightStart, t).Knots;
        var later = Wind(nightStart, t.AddHours(1)).Knots;
        return later < now ? "easing" : later > now ? "building" : "steady";
    }

    // ------------------------------------------------------------ sun

    /// <summary>NOAA sunrise and sunset at the ship (solar zenith 90.833°).</summary>
    public static (DateTimeOffset Rise, DateTimeOffset Set) Sun(DateTimeOffset day)
    {
        var date = new DateTimeOffset(day.Year, day.Month, day.Day, 0, 0, 0, day.Offset);
        var g = 2 * Math.PI / 365 * (date.DayOfYear - 1);
        var eqTime = 229.18 * (0.000075 + 0.001868 * Math.Cos(g) - 0.032077 * Math.Sin(g) - 0.014615 * Math.Cos(2 * g) - 0.040849 * Math.Sin(2 * g));
        var decl = 0.006918 - 0.399912 * Math.Cos(g) + 0.070257 * Math.Sin(g) - 0.006758 * Math.Cos(2 * g)
            + 0.000907 * Math.Sin(2 * g) - 0.002697 * Math.Cos(3 * g) + 0.00148 * Math.Sin(3 * g);
        var lat = Latitude * Math.PI / 180;
        var cosHa = Math.Cos(90.833 * Math.PI / 180) / (Math.Cos(lat) * Math.Cos(decl)) - Math.Tan(lat) * Math.Tan(decl);
        var ha = Math.Acos(Math.Clamp(cosHa, -1, 1)) * 180 / Math.PI;
        var offset = day.Offset.TotalMinutes;
        var rise = 720 - 4 * (Longitude + ha) - eqTime + offset;
        var set = 720 - 4 * (Longitude - ha) - eqTime + offset;
        return (date.AddMinutes(Math.Round(rise)), date.AddMinutes(Math.Round(set)));
    }

    public static bool IsSunUp(DateTimeOffset t)
    {
        var (rise, set) = Sun(t);
        return t >= rise && t < set;
    }

    /// <summary>Dark, twilight (the half hour either side of the sun's edge) or daylight.</summary>
    public static Light LightAt(DateTimeOffset t)
    {
        var (rise, set) = Sun(t);
        if (t >= rise && t < set)
        {
            return Light.Daylight;
        }
        return t >= rise.AddMinutes(-30) && t < rise || t >= set && t < set.AddMinutes(30) ? Light.Twilight : Light.Dark;
    }

    // ------------------------------------------------------------ tide

    /// <summary>Slack water: ±45 min around each high and low ("current under 1 kn").</summary>
    public static readonly TimeSpan SlackHalfWidth = TimeSpan.FromMinutes(45);

    /// <summary>Tidal phase between the extremes around t: 0 at the last extreme, π at the next. Rate &gt; 0 = rising.</summary>
    public static (double Phase, double Rate) TidePhase(IReadOnlyList<TideExtreme> extremes, DateTimeOffset t)
    {
        TideExtreme? before = null, after = null;
        foreach (var e in extremes)
        {
            if (e.Time <= t)
            {
                before = e;
            }
            else
            {
                after = e;
                break;
            }
        }
        if (before is null || after is null)
        {
            return (Math.PI / 2, 0);
        }
        var phase = Math.PI * (t - before.Time).TotalMinutes / (after.Time - before.Time).TotalMinutes;
        var rising = before.Kind == TideKind.Low;
        return (phase, (rising ? 1 : -1) * Math.Sin(phase));
    }

    /// <summary>Tidal stream at the ship: 2.4 kn at mid-tide, near zero at slack.</summary>
    public static double CurrentKnots(IReadOnlyList<TideExtreme> extremes, DateTimeOffset t)
        => 2.4 * Math.Abs(Math.Sin(TidePhase(extremes, t).Phase));

    public static double LevelAt(IReadOnlyList<TidePoint> series, DateTimeOffset t)
    {
        if (series.Count == 0)
        {
            return HarmonicTide.Level(t);
        }
        if (t <= series[0].Time)
        {
            return series[0].Level;
        }
        for (var i = 1; i < series.Count; i++)
        {
            if (series[i].Time >= t)
            {
                var a = series[i - 1];
                var b = series[i];
                var k = (t - a.Time).TotalMinutes / Math.Max(1, (b.Time - a.Time).TotalMinutes);
                return a.Level + (b.Level - a.Level) * k;
            }
        }
        return series[^1].Level;
    }

    /// <summary>
    /// Cuts [from, to) at every slack edge and front edge. Inside the front: Front. Inside slack: HW/LW slack.
    /// Elsewhere Flood or Ebb by the tide's direction. Each segment carries the strongest wind forecast inside it.
    /// </summary>
    public static IImmutableList<Segment> Segments(DateTimeOffset from, DateTimeOffset to, IReadOnlyList<TideExtreme> extremes, IEnumerable<WeatherFront> fronts)
    {
        var frontList = fronts.ToList();
        var slacks = extremes
            .Select(e => (Start: e.Time - SlackHalfWidth, End: e.Time + SlackHalfWidth, e.Kind))
            .Where(s => s.End > from && s.Start < to)
            .ToList();
        var cuts = new SortedSet<DateTimeOffset> { from, to };
        foreach (var s in slacks)
        {
            Add(s.Start);
            Add(s.End);
        }
        foreach (var f in frontList)
        {
            Add(f.Start);
            Add(f.End);
        }

        var list = new List<Segment>();
        var points = cuts.ToList();
        for (var i = 0; i < points.Count - 1; i++)
        {
            var (a, b) = (points[i], points[i + 1]);
            var mid = a + (b - a) / 2;
            var front = frontList.FirstOrDefault(f => mid >= f.Start && mid < f.End);
            var slack = slacks.FirstOrDefault(s => mid >= s.Start && mid < s.End);
            SegmentKind kind;
            string label;
            if (front is not null)
            {
                kind = SegmentKind.Front;
                label = $"Front · {front.Direction} {front.Wind}";
            }
            else if (slack.End > slack.Start)
            {
                kind = SegmentKind.Slack;
                label = slack.Kind == TideKind.High ? "HW slack" : "LW slack";
            }
            else
            {
                kind = SegmentKind.Open;
                label = TidePhase(extremes, mid).Rate > 0 ? "Flood" : "Ebb";
            }
            var nightStart = NightStart(mid);
            var (dir, knots) = Strongest(nightStart, a, b);
            if (list.Count > 0 && list[^1].Kind == kind && list[^1].Label == label)
            {
                // Same water either side of a cut (a slack edge inside the front): one segment.
                var prev = list[^1];
                list[^1] = prev with { End = b, Wind = Math.Max(prev.Wind, knots), WindDir = knots > prev.Wind ? dir : prev.WindDir };
                continue;
            }
            list.Add(new Segment($"s{list.Count}", a, b, kind, label, dir, knots));
        }
        return list.ToImmutableList();

        void Add(DateTimeOffset t)
        {
            if (t > from && t < to)
            {
                cuts.Add(t);
            }
        }
    }

    private static (string Dir, int Knots) Strongest(DateTimeOffset nightStart, DateTimeOffset a, DateTimeOffset b)
    {
        var best = Wind(nightStart, a);
        for (var t = a.AddMinutes(5); t < b; t = t.AddMinutes(5))
        {
            var w = Wind(NightStart(t), t);
            if (w.Knots > best.Knots)
            {
                best = w;
            }
        }
        return best;
    }

    // ------------------------------------------------------------ program

    /// <summary>The fixed work of one cycle: the night's evening casts, transit and logging, then the next afternoon's repeat run.</summary>
    public static IImmutableList<Activity> Program(DateTimeOffset n0)
    {
        Activity A(string id, string title, string shortTitle, string station, Lane lane, int start, int minutes, string sub = "",
            double? toNm = null, int cast = 0, int[]? bottles = null)
            => new($"{id}@{n0:MMdd}", title, shortTitle, station, lane, n0.AddMinutes(start), minutes, sub, null, toNm, cast, bottles);

        var front = Front(n0);
        return ImmutableList.Create(
            A("qc", "QC casts P-09 to P-11", "QC P-09–11", "", Lane.Science, 60, 100, "Profiles against the bottle salinities"),
            A("ctd11", "CTD and rosette", "P-11 CTD", "P-11", Lane.Deck, 90, 45, "To 205 m · 12 bottles", cast: 205, bottles: [200, 100, 50, 25, 10, 2]),
            A("net11", "Plankton net", "P-11 net", "P-11", Lane.Deck, 140, 30, "Bongo, 0–100 m"),
            A("tr12", "Transit to P-12 · 4.9 nm", "To P-12", "P-12", Lane.Bridge, 220, 50, "4.9 nm · echosounder on", toNm: 48.0),
            A("run", "Echosounder logging, SL-04", "Echosounder log", "", Lane.Science, 270, 180, "38 kHz, ADCP"),
            A("hove", "Hove to for the NW front", "Hove to", "", Lane.Bridge, 570, (int)(front.End - front.Start).TotalMinutes, $"{front.Direction} {front.Wind}, no deck work"),
            A("tr09", "Steam to P-09 · 26.8 nm", "To P-09", "P-09", Lane.Bridge, 1035, 165, "26.8 nm · ADCP and echosounder logging", toNm: 31.0),
            A("ctd09", "CTD and rosette", "P-09 CTD", "P-09", Lane.Deck, 1200, 45, "To 260 m · repeat station", cast: 260, bottles: [250, 100, 50, 25, 10, 2]),
            A("sec09", "Secchi disk and phytoplankton", "P-09 Secchi", "P-09", Lane.Deck, 1250, 25, "Needs daylight"),
            A("tr10", "Steam to P-10 · 6.4 nm", "To P-10", "P-10", Lane.Bridge, 1280, 40, "6.4 nm", toNm: 37.4),
            A("ctd10", "CTD cast", "P-10 CTD", "P-10", Lane.Deck, 1325, 45, "To 320 m · 6 bottles", cast: 320, bottles: [300, 100, 50, 25, 10, 2]),
            A("tr11", "Steam to P-11 · 5.7 nm", "To P-11", "P-11", Lane.Bridge, 1380, 40, "5.7 nm · on station for the evening casts", toNm: 43.1));
    }

    public static VoyageNight Night(DateTimeOffset n0, DateTimeOffset now, IReadOnlyList<TideExtreme> extremes)
    {
        var front = Front(n0);
        var sunrise = Sun(n0.AddDays(1)).Rise;
        var segments = Segments(n0, n0.AddMinutes(VoyageNight.SpanMinutes), extremes, [front]);
        return new VoyageNight(n0, now, sunrise, front, segments, Program(n0));
    }

    // ------------------------------------------------------------ fit

    /// <summary>
    /// Whether a job fits a segment, and where. Rules, in order: behind now; slack; wind; daylight; travel and
    /// not-before; bump past busy deck work in 5-minute steps; room left (start only for releases); watch-change warning.
    /// </summary>
    public static FitResult Evaluate(StationJob job, Segment seg, IEnumerable<Activity> plan, VoyageNight night)
    {
        var now = night.Now;
        var n = job.Needs;
        if (seg.End <= now.AddMinutes(10))
        {
            return FitResult.No("Already behind us");
        }
        if (n.Slack && seg.Kind != SegmentKind.Slack)
        {
            return FitResult.No("Needs slack water, current under 1 kn");
        }
        if (seg.Wind >= n.Wind)
        {
            return FitResult.No(seg.Kind == SegmentKind.Front
                ? $"{night.Front.Direction} front, {night.Front.Wind} on deck"
                : $"Wind {seg.Wind} kn, limit {n.Wind}");
        }
        var daylightReason = $"Needs daylight, sunrise {night.Sunrise.ToString("HH:mm", Inv)}";
        if (n.Daylight && seg.End <= night.Sunrise)
        {
            return FitResult.No(daylightReason);
        }

        var planList = plan as IReadOnlyCollection<Activity> ?? plan.ToList();
        var after = job.NotBefore < 0 ? night.Sunrise : night.Start.AddMinutes(job.NotBefore);
        var travelNote = "";
        if (job.TravelFrom is { } from)
        {
            var prior = planList.Where(p => p.Station == from && p.Lane == Lane.Deck && p.End > night.Start && p.Start < night.End).ToList();
            if (prior.Count > 0)
            {
                var arrive = prior.Max(p => p.End).AddMinutes(job.Travel);
                after = arrive > after ? arrive : after;
                travelNote = $"Steaming from {from} takes {job.Travel} min";
            }
        }
        if (after >= seg.End.AddMinutes(-(n.StartOnly ? 10 : job.Minutes)))
        {
            return FitResult.No(travelNote.Length > 0 ? travelNote : n.Daylight ? daylightReason : "The ship isn’t on station yet");
        }

        var start = Max(seg.Start, now.AddMinutes(10), after);
        start = RoundUp5(start);
        var busy = planList.Where(p => p.Lane == Lane.Deck && p.StateAt(now) != ActivityState.Done && p.JobId != job.Id).ToList();
        for (var pass = 0; pass < 6; pass++)
        {
            var moved = false;
            foreach (var p in busy)
            {
                if (start < p.End && start.AddMinutes(job.Minutes) > p.Start)
                {
                    start = RoundUp5(p.End);
                    moved = true;
                }
            }
            if (!moved)
            {
                break;
            }
        }
        var ok = n.StartOnly ? start <= seg.End.AddMinutes(-10) : start.AddMinutes(job.Minutes) <= seg.End;
        if (!ok)
        {
            return FitResult.No("No room left in this window");
        }
        var change = night.WatchChange;
        var warn = start < change && start.AddMinutes(job.Minutes) > change
            ? $"The science watch changes at {change.ToString("HH:mm", Inv)}, in the middle of this cast. Science 2 should be on deck by {change.AddMinutes(-10).ToString("HH:mm", Inv)}."
            : "";
        return new FitResult(true, start, start.AddMinutes(job.Minutes), "", warn);
    }

    /// <summary>One option per segment still ahead of now.</summary>
    public static IImmutableList<FitOption> Options(StationJob job, IEnumerable<Activity> plan, VoyageNight night)
    {
        var planList = plan.ToList();
        return night.Segments
            .Where(s => s.End > night.Now.AddMinutes(10))
            .Select(s => new FitOption(s, Evaluate(job, s, planList, night)))
            .ToImmutableList();
    }

    public static FitOption? FirstFit(StationJob job, IEnumerable<Activity> plan, VoyageNight night)
        => Options(job, plan, night).FirstOrDefault(o => o.Fit.Fits);

    /// <summary>Places the queue in order, each at its first fit against the plan as it grows. Jobs with no fit stay queued.</summary>
    public static IImmutableList<Placement> PlaceAll(IEnumerable<string> queue, IEnumerable<Activity> plan, VoyageNight night)
    {
        var grown = plan.ToList();
        var placed = ImmutableList.CreateBuilder<Placement>();
        foreach (var job in Jobs.Where(j => queue.Contains(j.Id)))
        {
            var fit = FirstFit(job, grown, night);
            if (fit is null)
            {
                continue;
            }
            var p = new Placement(job.Id, night.Start, fit.Fit.Start);
            placed.Add(p);
            grown.Add(ToActivity(job, p));
        }
        return placed.ToImmutable();
    }

    public static Activity ToActivity(StationJob job, Placement p)
        => new($"{job.Id}@{p.Night:MMdd}", job.Title, job.Short, job.Station, Lane.Deck, p.Start, job.Minutes, job.Sub,
            job.Id, job.Nm, job.CastDepth, job.Bottles, Placed: true);

    /// <summary>Placed jobs plus the steaming they imply: a job that travels from a station leaves when the work there ends.</summary>
    public static IEnumerable<Activity> WithTransits(IReadOnlyList<Activity> placed, DateTimeOffset n0)
    {
        foreach (var a in placed)
        {
            yield return a;
            var job = Job(a.JobId!);
            if (job.TravelFrom is not { } from)
            {
                continue;
            }
            var prior = placed.Where(p => p.Station == from && p.End <= a.Start).OrderBy(p => p.End).LastOrDefault();
            var leave = prior?.End ?? a.Start.AddMinutes(-job.Travel);
            var minutes = (int)Math.Max(10, Math.Min(job.Travel, (a.Start - leave).TotalMinutes));
            var nm = Math.Abs(job.Nm - StationNm(from));
            yield return new Activity($"to-{job.Id}@{n0:MMdd}", $"Steam to {job.Station} · {nm.ToString("0.0", Inv)} nm", $"To {job.Station}",
                job.Station, Lane.Bridge, leave, minutes, $"{nm.ToString("0.0", Inv)} nm · {job.Travel} min", ToNm: job.Nm);
        }
    }

    // ------------------------------------------------------------ the whole voyage

    /// <summary>
    /// Last night's cycle and tonight's, with placements. Tonight uses the user's placements only; an earlier night the user
    /// never touched gets the first fits a planner would have chosen at 21:40.
    /// </summary>
    public static VoyageState Build(DateTimeOffset now, IReadOnlyList<TideExtreme> extremes, IEnumerable<Placement> placements)
    {
        var n0 = NightStart(now);
        var prev = n0.AddDays(-1);
        var night = Night(n0, now, extremes);
        var previous = Night(prev, now, extremes);
        var all = placements.ToList();

        var prevPlaced = all.Where(p => p.Night == prev).ToList();
        if (prevPlaced.Count == 0)
        {
            var planner = previous with { Now = prev.AddMinutes(220) };
            prevPlaced = PlaceAll(Jobs.Select(j => j.Id), previous.Program, planner).ToList();
        }
        var curPlaced = all.Where(p => p.Night == n0).ToList();

        var activities = previous.Program
            .Concat(WithTransits(prevPlaced.Select(p => ToActivity(Job(p.JobId), p)).ToList(), prev))
            .Concat(night.Program)
            .Concat(WithTransits(curPlaced.Select(p => ToActivity(Job(p.JobId), p)).ToList(), n0))
            .OrderBy(a => a.Start)
            .ThenBy(a => a.Lane)
            .ToImmutableList();
        var queue = Jobs.Select(j => j.Id).Where(id => curPlaced.All(p => p.JobId != id)).ToImmutableList();
        return new VoyageState(now, night, previous, activities, queue, curPlaced.ToImmutableList());
    }

    /// <summary>Ship's distance along SL-04 at t: on station after deck work, moving along each transit.</summary>
    public static double ShipNm(IEnumerable<Activity> activities, DateTimeOffset t)
    {
        var pos = StationNm("P-11");
        foreach (var a in activities.OrderBy(a => a.Start))
        {
            if (a.Start > t)
            {
                break;
            }
            if (a.ToNm is { } to && a.Lane == Lane.Bridge)
            {
                if (t >= a.End)
                {
                    pos = to;
                }
                else
                {
                    var k = (t - a.Start).TotalMinutes / Math.Max(1, a.Minutes);
                    pos += (to - pos) * k;
                    return pos;
                }
            }
            else if (a.Lane == Lane.Deck && a.Station.Length > 0)
            {
                pos = StationNm(a.Station);
            }
        }
        return pos;
    }

    public static string? StationAt(double nm) => Stations.FirstOrDefault(s => Math.Abs(s.Nm - nm) < 0.05).Name;

    private static DateTimeOffset Max(params DateTimeOffset[] values) => values.Max();

    private static DateTimeOffset RoundUp5(DateTimeOffset t)
    {
        var m = t.Minute % 5;
        var whole = new DateTimeOffset(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, t.Offset);
        if (m == 0 && t.Second == 0 && t.Millisecond == 0)
        {
            return whole;
        }
        return whole.AddMinutes(5 - m);
    }
}
