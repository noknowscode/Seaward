using System.Globalization;

namespace UnoSurvey.Presentation;

// Today: what the deck is doing, what comes next, the water for the plan day and the day's list.
// Every value is the prototype's rule run on the live voyage (see Voyage).

public sealed record TodayTop(string Title, string Meta, string Clock, string ClockSub);

/// <summary>A labelled figure in the Now panel: "Depth 98 of 120 m".</summary>
public sealed record Figure(string Name, string Value, string Unit);

/// <summary>
/// What the cast profile draws. A class, so MVUX hands it to the canvas as it is.
/// Reached is the deepest point so far: the trace runs to it, the dashed line from it to MaxDepth.
/// </summary>
public sealed class CastTrace
{
    public required double Nm { get; init; }
    public required int MaxDepth { get; init; }
    public required double Depth { get; init; }
    public required double Reached { get; init; }
    public required IReadOnlyList<int> Bottles { get; init; }
    public required int Fired { get; init; }
}

/// <summary>Where a cast stands: its tag, the rate figure, the rosette's depth and the bottles fired so far.</summary>
public sealed record CastPhase(string Tag, string RateKey, string Rate, double Depth, double Reached, int Fired);

public sealed record NowCard(bool HasJob, string Title, string Tag, bool IsCast, IImmutableList<Figure> Figures, string Note, string Aria, CastTrace? Trace)
{
    public bool HasTag => Tag.Length > 0;

    public bool HasNote => Note.Length > 0;
}

public sealed record CheckRow(string Name, string Value, bool Ok)
{
    public bool IsOff => !Ok;
}

public sealed record NextCard(bool HasJob, string Title, string Time, string Countdown, IImmutableList<CheckRow> Checks, string SignalLead, string SignalText)
{
    public bool HasChecks => Checks.Count > 0;
}

public sealed record Cond(string Value, string Sub);

/// <summary>At the ship: the six rows of the conditions panel.</summary>
public sealed record ShipView(Cond Wind, Cond Current, Cond Sea, Cond Air, Cond Visibility, Cond Sun);

public sealed record StationLabel(string Name, double Left);

/// <summary>
/// The echogram behind the ship: bed and scattering-layer depth per column over the last six hours. A class, so MVUX
/// hands it to the canvas as it is. Seed is the first column's index in absolute time, so the noise stays put as it slides.
/// </summary>
public sealed class EchoTrack
{
    public required double Range { get; init; }
    public required IReadOnlyList<double> Bed { get; init; }
    public required IReadOnlyList<double> Layer { get; init; }
    public required long Seed { get; init; }
}

public sealed record AlongView(
    string Meta,
    bool IsEcho,
    EchoTrack? Echo,
    IImmutableList<StationLabel> Stations,
    IImmutableList<string> X,
    IImmutableList<string> Y,
    string RampLo,
    string RampHi,
    string Note,
    string Aria)
{
    public bool IsTemp => !IsEcho;

    // One property per axis label: the page binds them directly.
    public string X0 => X[0];
    public string X1 => X[1];
    public string X2 => X[2];
    public string X3 => X[3];
    public string Y0 => Y[0];
    public string Y1 => Y[1];
    public string Y2 => Y[2];
    public string Y3 => Y[3];
}

public sealed record TodayView(
    TodayTop Top,
    NowCard Now,
    NextCard Next,
    ShipView Ship,
    string Clock,
    string TideMeta,
    string TideAria,
    TimelineScene Scene,
    AlongView Along)
{
    public bool Ready => true;
}

/// <summary>One row of the day's list. Id is the activity's, or the log entry's.</summary>
public sealed partial record TodayRow(string Id, string Time, string Title, string Sub, string Window, bool Ram, bool Under, bool IsDone, bool IsNow, string Label)
{
    public bool IsOpen => !IsDone;
}

public sealed partial record TodayGroup(string Key, string Name, string Count, bool IsOpen, IImmutableList<TodayRow> Rows)
{
    public string Aria => $"{Name}, {Count}";
}

public sealed record TodayPlan(string Title, string Summary, IImmutableList<TodayGroup> Groups, string EmptyText)
{
    public bool IsEmpty => Groups.Count == 0;
}

public static class TodayViews
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const double LineFrom = SectionField.LineFrom, LineTo = SectionField.LineTo;

    /// <summary>The span the water chart and the day's list cover: 06:00 on the plan day to 06:00 the next.</summary>
    public static (DateTimeOffset From, DateTimeOffset To) DaySpan(DateTimeOffset now)
    {
        var from = Voyage.PlanDay(now).AddHours(6);
        return (from, from.AddHours(24));
    }

    public static TodayView Build(VoyageState v, TideSeries tides, SurveyLine line, DateTimeOffset sessionStart, TimeZoneInfo zone, bool echo)
    {
        var (from, to) = DaySpan(v.Now);
        var segments = DaySegments(v.Now, tides.Extremes);
        return new TodayView(
            Top(v, sessionStart, zone),
            Now(v),
            Next(v, tides.Extremes, segments),
            Ship(v, tides.Extremes),
            Hhmm(v.Now),
            $"Rimouski gauge · {(tides.IsLive ? "live" : "tide model")}, {Hhmm(from)} {from.ToString("ddd", Inv)} to {Hhmm(to)} {to.ToString("ddd", Inv)}",
            TideAria(v.Now, tides.Extremes, segments),
            Scene(v, tides, segments),
            Along(v, line, echo));
    }

    // ------------------------------------------------------------ top

    /// <summary>The line's ends, for the position under the title: 0 nm off Rimouski, the far end out in the estuary.</summary>
    private const double LatAt0 = 48 + 27.0 / 60, LonAt0 = -(69 + 20.0 / 60), LatAtEnd = 48 + 45.0 / 60, LonAtEnd = -(67 + 50.5 / 60), LineLength = 61.9;

    public static TodayTop Top(VoyageState v, DateTimeOffset sessionStart, TimeZoneInfo zone)
    {
        var now = v.Now;
        var day = Math.Clamp(4 + (Voyage.PlanDay(now) - Voyage.PlanDay(sessionStart)).Days, 1, 9);
        var nm = Voyage.ShipNm(v.Activities, now);
        var where = Voyage.StationAt(nm) is { } st
            ? $"station {st}"
            : v.Current(Lane.Bridge) is { ToNm: not null } b ? $"steaming to {b.Station}" : $"{nm.ToString("0.0", Inv)} nm";
        return new TodayTop(
            now.ToString("dddd d MMMM", Inv),
            $"Leg 2, day {day} of 9 · Line SL-04, {where} · {Position(nm)}",
            Hhmm(now),
            $"ship time {ClockText.ZoneAbbrev(zone, now)} · {now.ToUniversalTime().ToString("HH:mm", Inv)} UTC");
    }

    /// <summary>"48°43.8′N 67°56.4′W", interpolated along the line.</summary>
    public static string Position(double nm)
    {
        var k = Math.Clamp(nm / LineLength, 0, 1);
        var lat = LatAt0 + (LatAtEnd - LatAt0) * k;
        var lon = LonAt0 + (LonAtEnd - LonAt0) * k;
        return $"{Dm(lat)}′N {Dm(-lon)}′W";

        static string Dm(double deg)
        {
            var d = Math.Floor(deg);
            var m = (deg - d) * 60;
            if (Math.Round(m, 1) >= 60)
            {
                (d, m) = (d + 1, 0);
            }
            return $"{d.ToString("0", Inv)}°{m.ToString("00.0", Inv)}";
        }
    }

    // ------------------------------------------------------------ now

    public static NowCard Now(VoyageState v)
    {
        var now = v.Now;
        var deck = v.Current(Lane.Deck);
        if (deck is null)
        {
            var bridge = v.Current(Lane.Bridge);
            var next = v.NextDeck;
            var (dir, kn) = Voyage.Wind(v.Night.Start, now);
            var shipNm = Voyage.ShipNm(v.Activities, now);
            var state = bridge switch
            {
                { ToNm: not null } => $"Steaming to {bridge.Station}",
                not null => bridge.Title,
                _ => Voyage.StationAt(shipNm) is { } at ? $"On station {at}" : "Between stations",
            };
            var figures = ImmutableList.Create(
                new Figure("Bridge", bridge is null ? "On station" : bridge.Short, ""),
                new Figure("Until", bridge is null ? "—" : Hhmm(bridge.End), ""),
                new Figure("Wind", $"{dir} {kn}", "kn"),
                new Figure("Next on deck", next is null ? "—" : Hhmm(next.Start), ""));
            return new NowCard(false, "Nothing on deck", "", false, figures,
                next is null ? $"{state}. No more deck work today." : $"{state}. {next.LongTitle} starts at {Hhmm(next.Start)}.",
                $"Nothing on deck. {state}.", null);
        }

        if (deck.IsCast)
        {
            var phase = CastAt(deck, now);
            var nm = Voyage.StationNm(deck.Station);
            var temp = SectionField.Temperature(nm, phase.Depth);
            var bottles = (deck.Bottles ?? []).OrderByDescending(b => b).ToArray();
            var figures = ImmutableList.Create(
                new Figure("Depth", Math.Floor(phase.Depth).ToString("0", Inv), $"of {deck.CastDepth} m"),
                new Figure(phase.RateKey, phase.Rate, ""),
                new Figure("Temperature", Minus(temp.ToString("0.00", Inv)), "°C"),
                new Figure("Bottles fired", phase.Fired.ToString(Inv), $"of {bottles.Length}"),
                new Figure("Started", Hhmm(deck.Start), ""),
                new Figure("On deck", $"≈ {Hhmm(deck.End)}", ""));
            var trace = new CastTrace
            {
                Nm = nm,
                MaxDepth = deck.CastDepth,
                Depth = phase.Depth,
                Reached = phase.Reached,
                Bottles = bottles,
                Fired = phase.Fired,
            };
            return new NowCard(true, deck.LongTitle, phase.Tag, true, figures, CastNote(bottles, phase, ScienceWatch(v.Night.Start, now)),
                $"Temperature profile at {deck.Station} down to {Math.Floor(phase.Reached).ToString("0", Inv)} m, {Minus(temp.ToString("0.0", Inv))} degrees at the rosette.",
                trace);
        }

        var job = deck.JobId is { } id ? Voyage.Job(id) : null;
        var elapsed = (int)Math.Clamp((now - deck.Start).TotalMinutes, 0, deck.Minutes);
        var depth = SectionField.Bathymetry(Voyage.StationNm(deck.Station));
        var plain = ImmutableList.Create(
            new Figure("Started", Hhmm(deck.Start), ""),
            new Figure("On deck until", $"≈ {Hhmm(deck.End)}", ""),
            new Figure("Elapsed", elapsed.ToString(Inv), $"of {deck.Minutes} min"),
            new Figure("Water depth", depth.ToString("0", Inv), "m"));
        return new NowCard(true, deck.LongTitle, "On deck", false, plain, job?.Note ?? deck.Sub, $"{deck.LongTitle}, until {Hhmm(deck.End)}.", null);
    }

    /// <summary>
    /// A cast in its slot: 5 min to deploy, down over half the travel time, up over the other half with a 2 min hold at
    /// each bottle, 5 min to recover. Travel is what the slot leaves after deploying, recovering and the holds.
    /// </summary>
    public static CastPhase CastAt(Activity a, DateTimeOffset now)
    {
        var bottles = (a.Bottles ?? []).OrderByDescending(b => b).ToArray();
        var max = (double)a.CastDepth;
        var m = (now - a.Start).TotalMinutes;
        var travel = Math.Max(4, a.Minutes - 10 - 2 * bottles.Length);
        var speed = max / (travel / 2.0);
        var rate = $"{(speed / 60).ToString("0.0", Inv)} m/s";
        if (m < 5)
        {
            return new CastPhase("Deploying", "Deploying", $"{Math.Ceiling(5 - Math.Max(0, m)).ToString("0", Inv)} min", 0, 0, 0);
        }
        if (m < 5 + travel / 2.0)
        {
            var d = speed * (m - 5);
            return new CastPhase("Casting", "Descending", rate, d, d, 0);
        }
        var t = m - 5 - travel / 2.0;
        var z = max;
        var fired = 0;
        foreach (var b in bottles)
        {
            var leg = (z - b) / speed;
            if (t < leg)
            {
                return new CastPhase("Hauling", "Ascending", rate, z - t * speed, max, fired);
            }
            t -= leg;
            z = b;
            if (t < 2)
            {
                return new CastPhase(fired == 0 ? "At bottom" : "Holding", "Holding", $"{Math.Ceiling(2 - t).ToString("0", Inv)} min", z, max, fired + 1);
            }
            t -= 2;
            fired++;
        }
        var up = z / speed;
        return t < up
            ? new CastPhase("Hauling", "Ascending", rate, z - t * speed, max, fired)
            : new CastPhase("Recovering", "Recovering", "on deck", 0, max, fired);
    }

    private static string CastNote(int[] bottles, CastPhase phase, string watch)
    {
        if (bottles.Length == 0)
        {
            return $"{watch} is on deck.";
        }
        if (phase.Fired == 0)
        {
            return $"Bottles fire {Depths(bottles)} on the way up. {watch} is on deck.";
        }
        if (phase.Fired >= bottles.Length)
        {
            return phase.Tag == "Recovering"
                ? $"All {bottles.Length} bottles fired. Sampling starts once the rosette is on deck."
                : $"All {bottles.Length} bottles fired. The rosette is on its way up.";
        }
        return $"Bottle {phase.Fired} fired at {bottles[phase.Fired - 1]} m. Bottle {phase.Fired + 1} fires at {bottles[phase.Fired]} m on the way up.";
    }

    /// <summary>"at 120 m and at 5 m", "at 200, 100, 50, 25, 10 and 2 m".</summary>
    private static string Depths(int[] bottles)
        => bottles.Length switch
        {
            1 => $"at {bottles[0]} m",
            2 => $"at {bottles[0]} m and at {bottles[1]} m",
            _ => $"at {string.Join(", ", bottles[..^1])} and {bottles[^1]} m",
        };

    /// <summary>Science 1 holds 18–02, Science 2 02–10; the day watch covers the rest.</summary>
    public static string ScienceWatch(DateTimeOffset nightStart, DateTimeOffset t)
    {
        var m = ((t - nightStart).TotalMinutes % 1440 + 1440) % 1440;
        return m < 480 ? "Science watch 1" : m < 960 ? "Science watch 2" : "The day science watch";
    }

    // ------------------------------------------------------------ next

    public static NextCard Next(VoyageState v, IReadOnlyList<TideExtreme> extremes, IReadOnlyList<Segment> segments)
    {
        var next = v.Activities.FirstOrDefault(a => a.Lane == Lane.Deck && a.Start > v.Now);
        if (next is null)
        {
            return new NextCard(false, "Nothing else planned today", "", "", [], "", "");
        }
        var lights = !Voyage.IsSunUp(next.Start);
        return new NextCard(
            true,
            next.LongTitle,
            Hhmm(next.Start),
            $"in {In(next.Start - v.Now)} · {Hours(next.Minutes)} on deck",
            Checks(next, v, extremes, segments),
            $"Up at {Hhmm(next.Start)},",
            $"{(lights ? "red, white, red" : "ball, diamond, ball")} until about {Hhmm(next.End)}.");
    }

    /// <summary>What a job needs: the queue's own needs, or for the fixed program what its kind of work needs.</summary>
    public static Needs NeedsOf(Activity a)
    {
        if (a.JobId is { } id)
        {
            return Voyage.Job(id).Needs;
        }
        if (a.Title.Contains("Secchi", StringComparison.Ordinal))
        {
            return new Needs(Slack: false, Wind: 25, Daylight: true);
        }
        return a.Title.Contains("net", StringComparison.OrdinalIgnoreCase) ? new Needs(false, 30) : new Needs(false, 25);
    }

    public static IImmutableList<CheckRow> Checks(Activity a, VoyageState v, IReadOnlyList<TideExtreme> extremes, IReadOnlyList<Segment> segments)
    {
        var needs = NeedsOf(a);
        var rows = new List<CheckRow>();
        var seg = segments.FirstOrDefault(s => s.Contains(a.Start));
        if (needs.Slack)
        {
            rows.Add(seg is { Kind: SegmentKind.Slack }
                ? new CheckRow("Slack water", needs.StartOnly
                    ? $"Until {Hhmm(seg.End)}, release fires by {Hhmm(seg.End.AddMinutes(-10))}"
                    : $"{Hhmm(seg.Start)}–{Hhmm(seg.End)}, current under 1 kn", true)
                : new CheckRow("Slack water", $"Current {Voyage.CurrentKnots(extremes, a.Start).ToString("0.0", Inv)} kn at {Hhmm(a.Start)}", false));
        }

        var n0 = Voyage.NightStart(a.Start);
        var (dir, kn) = Voyage.Wind(n0, a.Start);
        rows.Add(new CheckRow("Wind", $"{dir} {kn} kn, {Voyage.WindTrend(n0, a.Start)}. Limit {needs.Wind} kn", kn < needs.Wind));

        if (needs.Daylight)
        {
            var (rise, set) = Voyage.Sun(a.Start);
            var lit = a.Start >= rise && a.Start < set;
            rows.Add(new CheckRow("Daylight",
                !lit ? $"Dark at {Hhmm(a.Start)}, sunrise {Hhmm(rise)}" : v.Now >= rise ? $"Sun up since {Hhmm(rise)}" : $"Sunrise {Hhmm(rise)}", lit));
        }

        var stationNm = Voyage.StationNm(a.Station);
        var shipNm = Voyage.ShipNm(v.Activities, v.Now);
        var dist = Math.Abs(stationNm - shipNm);
        if (dist < 0.05)
        {
            rows.Add(new CheckRow("On station", "The ship is on station now", true));
        }
        else
        {
            var transit = v.Activities.LastOrDefault(b => b.Lane == Lane.Bridge && b.ToNm is { } to && Math.Abs(to - stationNm) < 0.05 && b.End <= a.Start.AddMinutes(1));
            var from = Voyage.StationAt(shipNm);
            rows.Add(transit is not null
                ? new CheckRow("On station", $"{transit.Minutes} min from {from ?? "here"}, {dist.ToString("0.0", Inv)} nm", true)
                : new CheckRow("On station", $"{dist.ToString("0.0", Inv)} nm away, no transit planned", false));
        }
        return rows.ToImmutableList();
    }

    // ------------------------------------------------------------ at the ship

    public static ShipView Ship(VoyageState v, IReadOnlyList<TideExtreme> extremes)
    {
        var now = v.Now;
        var n0 = v.Night.Start;
        var (dir, kn) = Voyage.Wind(n0, now);
        var current = Voyage.CurrentKnots(extremes, now);
        var rate = Voyage.TidePhase(extremes, now).Rate;
        var slackAt = extremes.FirstOrDefault(e => e.Time > now.AddMinutes(-45));
        var hs = 0.087 * kn;
        var air = AirAt(now);
        var water = SectionField.Temperature(Voyage.ShipNm(v.Activities, now), 2);
        var front = FrontAt(v, now);
        var (rise, set) = Voyage.Sun(now);
        var sun = now < rise
            ? new Cond($"rises {Hhmm(rise)}", $"sets {Hhmm(set)}")
            : now < set
                ? new Cond($"rose {Hhmm(rise)}", $"sets {Hhmm(set)}")
                : new Cond($"set {Hhmm(set)}", $"rises {Hhmm(Voyage.Sun(now.AddDays(1)).Rise)}");
        var spray = air < -2 && kn >= 25 ? "freezing spray likely" : air < 0 ? "freezing spray unlikely" : "no icing";
        var visibility = front switch
        {
            { } f when now >= f.Start && now < f.End => new Cond("2 nm", "snow showers"),
            { } f when f.Start - now < TimeSpan.FromHours(8) => new Cond("6 nm", "light snow later"),
            _ => new Cond("10 nm", "clear"),
        };
        return new ShipView(
            new Cond($"{dir} {kn} kn", $"gusts {kn + 5}, {Voyage.WindTrend(n0, now)}"),
            new Cond($"{current.ToString("0.0", Inv)} kn",
                $"{(rate > 0 ? "flood" : "ebb")}{(slackAt is null ? "" : $", slack {Hhmm(slackAt.Time)}")}"),
            new Cond($"{hs.ToString("0.0", Inv)} m", $"period {(3 + hs * 2.2).ToString("0", Inv)} s"),
            new Cond($"{Minus(air.ToString("0", Inv))} · {Minus(water.ToString("0.0", Inv))} °C", spray),
            visibility,
            sun);
    }

    /// <summary>Late-November air at the ship: −4.5 °C before dawn, −0.5 °C mid-afternoon.</summary>
    public static double AirAt(DateTimeOffset t)
        => -2.5 - 2 * Math.Cos(2 * Math.PI * (t.TimeOfDay.TotalHours - 3) / 24);

    /// <summary>The front now or the next one ahead.</summary>
    private static WeatherFront? FrontAt(VoyageState v, DateTimeOffset now)
        => new[] { v.Previous.Front, v.Night.Front, Voyage.Front(v.Night.Start.AddDays(1)) }.FirstOrDefault(f => f.End > now);

    // ------------------------------------------------------------ water

    public static IImmutableList<Segment> DaySegments(DateTimeOffset now, IReadOnlyList<TideExtreme> extremes)
    {
        var (from, to) = DaySpan(now);
        var n0 = Voyage.NightStart(now);
        return Voyage.Segments(from, to, extremes, [Voyage.Front(n0.AddDays(-1)), Voyage.Front(n0)]);
    }

    public static TimelineScene Scene(VoyageState v, TideSeries tides, IReadOnlyList<Segment> segments)
    {
        var (from, to) = DaySpan(v.Now);
        const double span = 1440;
        double F(DateTimeOffset t) => Math.Clamp((t - from).TotalMinutes / span, 0, 1);

        var (rise, set) = Voyage.Sun(from);
        var sun = ImmutableList.Create(
            new Shade(0, F(rise), false),
            new Shade(F(rise), F(set) - F(rise), true),
            new Shade(F(set), 1 - F(set), false));

        var bands = segments
            .Select(s => new BandMark(s.Id, F(s.Start), F(s.End) - F(s.Start), s.Kind, s.Kind == SegmentKind.Open ? "" : s.Label))
            .ToImmutableList();

        var ticks = Enumerable.Range(0, 9)
            .Select(i => from.AddHours(3 * i))
            .Select(t => new TickMark(F(t), t.Hour == 0 ? t.ToString("ddd", Inv) : t.ToString("HH", Inv), t.Hour == 0))
            .ToImmutableList();

        var predicted = tides.Predicted.Count > 0 ? tides.Predicted : (IReadOnlyList<TidePoint>)[];
        var observed = tides.Observed.Count > 1 ? tides.Observed : predicted;
        var observedUntil = observed.Count > 0 ? observed[^1].Time : DateTimeOffset.MinValue;
        var past = new List<LevelSample>();
        var future = new List<LevelSample>();
        for (var m = 0; m <= span; m += 6)
        {
            var t = from.AddMinutes(m);
            if (t <= v.Now)
            {
                past.Add(new LevelSample(F(t), Voyage.LevelAt(t <= observedUntil ? observed : predicted, t)));
            }
            if (t >= v.Now.AddMinutes(-6))
            {
                future.Add(new LevelSample(F(t), Voyage.LevelAt(predicted, t)));
            }
        }

        var inside = v.Activities.Where(a => a.Lane != Lane.Science && a.End > from && a.Start < to).ToList();
        var next = inside.FirstOrDefault(a => a.Lane == Lane.Deck && a.Start > v.Now);
        var rams = inside.Where(a => a.Lane == Lane.Deck)
            .Select(a => new RamMark(F(a.Start), Math.Max(0.012, F(a.End) - F(a.Start)), a.StateAt(v.Now) == ActivityState.Done, !Voyage.IsSunUp(a.Start)))
            .ToImmutableList();
        var chips = inside
            .Select(a => new LaneChip(a.Lane, F(a.Start), Math.Max(0.004, F(a.End) - F(a.Start)),
                a.Short.Length > 0 ? a.Short : a.Title,
                a.Lane == Lane.Deck ? a.Station : "",
                a.StateAt(v.Now) switch
                {
                    ActivityState.Done => ChipTone.Done,
                    ActivityState.Now => ChipTone.Now,
                    _ when ReferenceEquals(a, next) => ChipTone.Planned,
                    _ => ChipTone.Plain,
                }))
            .ToImmutableList();

        var nowF = (v.Now - from).TotalMinutes / span;
        var extremes = tides.Extremes
            .Where(e => e.Time >= from.AddMinutes(30) && e.Time <= to.AddMinutes(-30))
            .Select(e =>
            {
                var after = Math.Abs((e.Time - v.Now).TotalMinutes) < 120;
                return new ExtremeMark(after ? nowF + 0.006 : F(e.Time), e.Level, e.Kind == TideKind.High,
                    $"{(e.Kind == TideKind.High ? "HW" : "LW")} {Hhmm(e.Time)}", $"{e.Level.ToString("0.0", Inv)} m", after);
            })
            .ToImmutableList();

        return new TimelineScene(sun, F(rise), "", bands, ticks, past.ToImmutableList(), future.ToImmutableList(),
            nowF is >= 0 and <= 1 ? nowF : -1, $"Now {Hhmm(v.Now)}", rams, chips, extremes);
    }

    private static string TideAria(DateTimeOffset now, IReadOnlyList<TideExtreme> extremes, IReadOnlyList<Segment> segments)
    {
        var (from, to) = DaySpan(now);
        var ext = extremes.Where(e => e.Time >= from && e.Time <= to)
            .Select(e => $"{(e.Kind == TideKind.High ? "high" : "low")} water {Hhmm(e.Time)}");
        var slack = segments.Where(s => s.Kind == SegmentKind.Slack).Select(s => $"{Hhmm(s.Start)} to {Hhmm(s.End)}");
        var front = segments.Where(s => s.Kind == SegmentKind.Front).Select(s => $"{s.Label} {Hhmm(s.Start)} to {Hhmm(s.End)}");
        return $"Tide at Rimouski from {Hhmm(from)} {from.ToString("dddd", Inv)} to {Hhmm(to)} {to.ToString("dddd", Inv)}. "
               + $"{string.Join(", ", ext)}. Slack windows {string.Join(", ", slack)}. {string.Join(". ", front)}.";
    }

    // ------------------------------------------------------------ plan

    private static readonly (string Key, string Name, int From, int To)[] Groups =
    [
        ("overnight", "Overnight", -6, 6), ("morning", "Morning", 6, 12), ("afternoon", "Afternoon", 12, 18), ("tonight", "Tonight", 18, 30),
    ];

    /// <summary>
    /// The plan day's work, 18:00 the evening before to 06:00 the morning after, in four groups. A row is done once its
    /// end has passed, unless the crew marked it otherwise (<paramref name="flipped"/> holds the ids marked against the clock).
    /// A group with nothing left to do starts folded; <paramref name="toggled"/> holds the groups the crew opened or folded.
    /// </summary>
    public static TodayPlan Plan(
        VoyageState v,
        IReadOnlyList<TideExtreme> extremes,
        IReadOnlySet<string> flipped,
        IReadOnlyList<PlanEvent> logged,
        IReadOnlySet<string> toggled,
        string query)
    {
        var day = Voyage.PlanDay(v.Now);
        var segments = Voyage.Segments(day.AddHours(-6), day.AddHours(30), extremes,
            [Voyage.Front(day.AddHours(-6)), Voyage.Front(day.AddHours(18))]);
        var q = (query ?? "").Trim();

        var rows = new List<(DateTimeOffset At, TodayRow Row, string Search)>();
        foreach (var a in v.Activities.Where(a => a.Lane != Lane.Science && a.Start >= day.AddHours(-6) && a.Start < day.AddHours(30)))
        {
            var done = (a.End <= v.Now) ^ flipped.Contains(a.Id);
            var seg = segments.FirstOrDefault(s => s.Contains(a.Start));
            // The tag names what the job waits for: slack first, then daylight, else the water it falls in.
            var needs = NeedsOf(a);
            var window = a.Lane == Lane.Deck && needs.Daylight && !(needs.Slack && seg is { Kind: SegmentKind.Slack })
                ? "Daylight"
                : seg is null ? "" : seg.Kind == SegmentKind.Front ? "Front" : seg.Label;
            var hove = a.Lane == Lane.Bridge && a.ToNm is null;
            rows.Add((a.Start, new TodayRow(a.Id, Hhmm(a.Start), a.LongTitle, a.Sub, window, a.Lane == Lane.Deck, a.Lane == Lane.Bridge && !hove, done,
                !done && a.StateAt(v.Now) == ActivityState.Now, (done ? "Mark not done: " : "Mark done: ") + a.LongTitle),
                $"{a.LongTitle} {a.Sub} {a.Station}"));
        }
        foreach (var e in logged.Where(e => e.Time >= day.AddHours(-6) && e.Time < day.AddHours(30)))
        {
            // A log entry records what already happened: done unless the crew marked it otherwise.
            var done = !flipped.Contains(e.Id);
            rows.Add((e.Time, new TodayRow(e.Id, Hhmm(e.Time), e.Title, e.Detail, "Logged", false, false, done, false,
                (done ? "Mark not done: " : "Mark done: ") + e.Title), $"{e.Title} {e.Detail} {e.Station}"));
        }

        var groups = new List<TodayGroup>();
        var left = 0;
        foreach (var g in Groups)
        {
            var inGroup = rows
                .Where(r => r.At >= day.AddHours(g.From) && r.At < day.AddHours(g.To))
                .OrderBy(r => r.At)
                .ToList();
            var shown = q.Length == 0 ? inGroup : inGroup.Where(r => r.Search.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            left += inGroup.Count(r => !r.Row.IsDone);
            if (shown.Count == 0)
            {
                continue;
            }
            var open = shown.Count(r => !r.Row.IsDone);
            var foldedByDefault = open == 0;
            var isOpen = q.Length > 0 || (foldedByDefault == toggled.Contains(g.Key));
            groups.Add(new TodayGroup(g.Key, g.Name, open == 0 ? $"{shown.Count} done" : $"{open} to do", isOpen,
                shown.Select(r => r.Row).ToImmutableList()));
        }

        var deckLeft = v.Activities.Where(a => a.Lane == Lane.Deck && a.Start >= v.Now && a.Start < day.AddHours(30)).ToList();
        var outside = deckLeft.Count(a => Checks(a, v, extremes, segments).Any(c => !c.Ok && c.Name != "On station"));
        var summary = $"{left} to do · " + (outside == 0 ? "each fits a window" : $"{outside} outside {(outside == 1 ? "its window" : "their windows")}");
        return new TodayPlan(
            $"Plan for {day.ToString("dddd", Inv)}",
            summary,
            groups.ToImmutableList(),
            q.Length > 0 ? $"Nothing on today’s plan matches “{q}”." : "Nothing planned today.");
    }

    // ------------------------------------------------------------ along the line

    public static AlongView Along(VoyageState v, SurveyLine line, bool echo)
    {
        var awaiting = line.Casts.Count(c => c.Qc == QcStatus.Awaiting);
        var total = line.Casts.Count + line.Planned.Count;
        var meta = $"{line.Casts.Count} of {total} cast · {awaiting} waiting for QC";
        var stations = Voyage.Stations
            .Select(s => new StationLabel(s.Name, (s.Nm - LineFrom) / (LineTo - LineFrom)))
            .ToImmutableList();
        if (!echo)
        {
            return new AlongView(meta, false, null, stations, ["15 nm", "30", "45", "60 nm"], ["0 m", "100", "200", "300"],
                "−0.5 °C", "6.3 °C", "Cold intermediate layer near 80 m",
                "Temperature section along SL-04, 15 to 60 nautical miles, 0 to 350 metres. Cold layer near 80 m, warm deep water in the channel.");
        }

        var track = Echo(v.Activities, v.Now);
        var from = v.Now.AddHours(-6);
        var r = track.Range;
        var x = Enumerable.Range(0, 4).Select(i => Hhmm(from.AddHours(2 * i))).ToImmutableList();
        var y = ImmutableList.Create("0 m", (r / 3).ToString("0", Inv), (2 * r / 3).ToString("0", Inv), r.ToString("0", Inv));
        var (rise, set) = Voyage.Sun(v.Now);
        var note = rise > from && rise <= v.Now ? "Scattering layer sank after sunrise"
            : set > from && set <= v.Now ? "Scattering layer rose at dusk"
            : Voyage.IsSunUp(v.Now) ? "Scattering layer deep in daylight"
            : "Scattering layer near the surface at night";
        return new AlongView(meta, true, track, stations, x, y, "−86 dB", "−30 dB", note,
            $"Echogram at 38 kHz from {Hhmm(from)} to {Hhmm(v.Now)}, 0 to {r.ToString("0", Inv)} metres. {note}.");
    }

    public const int EchoColumns = 160;

    /// <summary>Bed and scattering layer under the ship across the last six hours, one value per column.</summary>
    public static EchoTrack Echo(IReadOnlyList<Activity> activities, DateTimeOffset now)
    {
        const double minutes = 360, step = minutes / EchoColumns;
        var from = now.AddMinutes(-minutes);
        var bed = new double[EchoColumns];
        var layer = new double[EchoColumns];
        for (var i = 0; i < EchoColumns; i++)
        {
            var t = from.AddMinutes((i + 0.5) * step);
            var b = SectionField.Bathymetry(Voyage.ShipNm(activities, t)) + 2 * Math.Sin(t.ToUnixTimeSeconds() / 60.0 / 37);
            var (rise, set) = Voyage.Sun(t);
            var lit = Sigmoid((t - rise).TotalMinutes / 12.6) * Sigmoid((set - t).TotalMinutes / 12.6);
            bed[i] = b;
            layer[i] = Math.Min(46 + 84 * lit, b - 15);
        }
        var range = Math.Ceiling((bed.Max() + 10) / 50) * 50;
        return new EchoTrack { Range = range, Bed = bed, Layer = layer, Seed = (long)Math.Floor(from.ToUnixTimeSeconds() / 60.0 / step) };

        static double Sigmoid(double x) => 1 / (1 + Math.Exp(-x));
    }

    /// <summary>Volume backscatter at 38 kHz (dB): the scattering layer, near-surface clutter, noise and the bed echo.</summary>
    public static double Sv(long column, double z, double bed, double layer)
    {
        var dsl = -63 - Math.Pow((z - layer) / 13, 2) * 4;
        var near = -70 - z * 0.12;
        var noise = Math.Sin(column * 12.9898 + z * 78.233) * 43758.5453;
        noise = (noise - Math.Floor(noise)) * 7 - 3.5;
        return z > bed - 4 ? -31 + (z - bed) * 0.4 + noise * 0.4 : Math.Max(Math.Max(dsl, near), -86) + noise;
    }

    /// <summary>The echogram's colour band for a backscatter value: how many of the eight steps between −86 and −30 dB it reaches.</summary>
    public static int SvBand(double sv)
    {
        var band = 0;
        for (var k = 1; k < 9; k++)
        {
            if (sv >= -86 + (-30 - -86) * k / 9.0)
            {
                band = k;
            }
        }
        return band;
    }

    // ------------------------------------------------------------ text

    public static string In(TimeSpan span)
    {
        var d = (int)Math.Max(0, Math.Round(span.TotalMinutes));
        var (h, m) = (d / 60, d % 60);
        return h > 0 ? $"{h} h {m:00} min" : $"{m} min";
    }

    public static string Hours(int minutes)
        => minutes < 60 ? $"{minutes} min" : minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60:00} min";

    private static string Minus(string s) => s.Replace('-', '−');

    private static string Hhmm(DateTimeOffset t) => t.ToString("HH:mm", Inv);
}
