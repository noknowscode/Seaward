using System.Globalization;

namespace UnoSurvey.Presentation;

public enum ChipTone { Planned, Now, Done }

public enum StationState { None, Done, Planned, Queued }

public enum NeedIcon { Water, Wind, Sun }

/// <summary>A strip of the light row: dark before sunrise, lit after.</summary>
public sealed record Shade(double Left, double Width, bool Lit);

/// <summary>A tide segment as drawn: slack and front bands carry a tag, open water does not.</summary>
public sealed record BandMark(string SegmentId, double Left, double Width, SegmentKind Kind, string Tag);

public sealed record TickMark(double Left, string Label, bool Day);

/// <summary>Water level at a fraction of the night.</summary>
public sealed record LevelSample(double F, double Level);

/// <summary>An activity on a lane. LongLabel and ShortLabel are the label candidates; the canvas fits one inside or beside the chip.</summary>
public sealed record LaneChip(Lane Lane, double Left, double Width, string LongLabel, string ShortLabel, ChipTone Tone);

/// <summary>A deck job's restricted-ability signal on the signal row. Lights at night, shapes by day.</summary>
public sealed record RamMark(double Left, double Width, bool Done, bool Lights);

/// <summary>Everything the timeline canvas draws that does not move with the cursor or a drag.</summary>
public sealed record TimelineScene(
    IImmutableList<Shade> Sun,
    double SunriseLeft,
    string SunriseText,
    IImmutableList<BandMark> Bands,
    IImmutableList<TickMark> Ticks,
    IImmutableList<LevelSample> Past,
    IImmutableList<LevelSample> Future,
    double NowLeft,
    string NowText,
    IImmutableList<RamMark> Rams,
    IImmutableList<LaneChip> Chips)
{
    public bool HasNow => NowLeft is >= 0 and <= 1;

    /// <summary>Water level at a fraction, read off the drawn trace.</summary>
    public double LevelAt(double f)
    {
        var all = Past.Concat(Future).OrderBy(s => s.F).ToList();
        if (all.Count == 0)
        {
            return 0;
        }
        if (f <= all[0].F)
        {
            return all[0].Level;
        }
        for (var i = 1; i < all.Count; i++)
        {
            if (all[i].F >= f)
            {
                var (a, b) = (all[i - 1], all[i]);
                var k = b.F > a.F ? (f - a.F) / (b.F - a.F) : 0;
                return a.Level + (b.Level - a.Level) * k;
            }
        }
        return all[^1].Level;
    }
}

/// <summary>How a queued job fares in one segment: the drag's band tint, drop tag and ghost status.</summary>
public sealed record SegmentFit(
    string SegmentId,
    double Left,
    double Width,
    bool Fits,
    bool Ahead,
    double StartF,
    double EndF,
    string DropText,
    string GhostText);

public sealed record QueueCard(
    string JobId,
    string Station,
    string Title,
    IImmutableList<string> Needs,
    string DurText,
    bool Fits,
    string FitText,
    bool IsSelected,
    string Aria,
    IImmutableList<SegmentFit> Segments);

public sealed record StationMark(string Name, double Left, StationState State, bool IsSelected, string Aria)
{
    public bool Neutral => !IsSelected && State == StationState.None;

    public bool ShowDone => !IsSelected && State == StationState.Done;

    public bool ShowPlanned => !IsSelected && State is StationState.Planned or StationState.Queued;
}

public sealed record NeedRow(NeedIcon Icon, string Text)
{
    public bool IsWater => Icon == NeedIcon.Water;

    public bool IsWind => Icon == NeedIcon.Wind;

    public bool IsSun => Icon == NeedIcon.Sun;
}

public sealed record OptionRow(string SegmentId, string Name, string When, string Why, bool Fits, bool IsChosen);

public sealed record Inspector(
    bool IsOpen,
    string JobId,
    string Title,
    string Meta,
    IImmutableList<NeedRow> Needs,
    IImmutableList<OptionRow> Options,
    string Warning,
    bool CanPlace,
    string PlaceLabel,
    string Gear,
    string Crew,
    string Note)
{
    public static readonly Inspector Closed = new(false, "", "", "", [], [], "", false, "Place", "", "", "");

    public bool HasWarning => Warning.Length > 0;
}

/// <summary>The night plan page, minus what moves with the cursor (see <see cref="CursorView"/>).</summary>
public sealed record NightView(
    string Subtitle,
    string When,
    string SendLabel,
    bool CanSend,
    bool IsSending,
    bool IsSent,
    string SentBanner,
    string GaugeState,
    TimelineScene Scene,
    IImmutableList<StationMark> Stations,
    IImmutableList<QueueCard> Queue,
    string QueueCount,
    string QueueFoot,
    bool CanPlaceAll,
    Inspector Inspector)
{
    /// <summary>True once a value has arrived: the skeleton binds to it and shows until then.</summary>
    public bool Ready => true;

    public bool HasQueue => Queue.Count > 0;

    public bool QueueEmpty => Queue.Count == 0;

    public bool IsIdle => !IsSending && !IsSent;
}

/// <summary>What the time cursor reads: its place, the conditions there and the ship's position along the line.</summary>
public sealed record CursorView(
    double Fraction,
    bool Live,
    double Minutes,
    string Clock,
    string Day,
    string Tide,
    string TideTrend,
    string Current,
    string CurrentDir,
    string Wind,
    string Light,
    bool DeckOpen,
    double ShipLeft,
    string ShipText)
{
    public string DeckText => DeckOpen ? "Deck open" : "Deck closed";

    public string SliderText => $"{Clock}, {Day}";
}

/// <summary>A drop of a queued job on a tide segment.</summary>
public sealed record DropRequest(string JobId, string SegmentId);

/// <summary>The page's toast. Id tells a newer toast from the one a timer is about to clear.</summary>
public sealed partial record PageToast(int Id, string Text, bool CanUndo, bool Show)
{
    public static readonly PageToast None = new(0, "", false, false);
}

/// <summary>Pure projections for the night plan page. Each rule here is the prototype's, run on the live voyage.</summary>
public static class NightViews
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const double LineFrom = SectionField.LineFrom, LineTo = SectionField.LineTo;

    /// <summary>The cursor's time: following now (clamped into the night) unless the crew moved it.</summary>
    public static DateTimeOffset CursorTime(VoyageNight night, TimeCursor cursor)
    {
        var t = cursor.At ?? night.Now;
        return t < night.Start ? night.Start : t > night.End ? night.End : t;
    }

    public static NightView Build(VoyageState v, TideSeries tides, PlanBook book, string selected, string choice)
    {
        var night = v.Night;
        var plan = v.NightPlan.ToList();
        var queue = v.Queue.Select(Voyage.Job).ToList();

        var cards = queue.Select(j => Card(j, plan, night, selected)).ToImmutableList();
        var fitsBeforeFront = queue.Count(j => Voyage.FirstFit(j, plan, night) is { } f && f.Fit.Start < night.Front.Start);
        var front = $"the {night.Front.Direction} front";
        var frontAt = Hhmm(night.Front.Start);
        var n = queue.Count;
        var foot = n == 0 ? ""
            : fitsBeforeFront == n ? $"{(n == 1 ? "It fits" : $"All {n} fit")} before {front} arrives at {frontAt}."
            : fitsBeforeFront == 0 ? $"{(n == 1 ? "It can’t go before" : "None can go before")} {front} at {frontAt}. The HW slack after sunrise is the next chance."
            : $"{fitsBeforeFront} of {n} fit before {front} arrives at {frontAt}. The rest wait for the HW slack after sunrise.";

        var subtitle = n == 0
            ? "Every station has a working window. Send the plan so the bridge can call the deck crew."
            : $"{n} {(n > 1 ? "stations still need" : "station still needs")} a working window. Slack water and {front} decide where they go.";

        var sent = book.Send == SendState.Sent && !book.Dirty;
        return new NightView(
            subtitle,
            When(v),
            book.SendLabel,
            book.CanSend,
            book.Send == SendState.Sending,
            sent,
            $"Plan v{book.Version} is on the bridge display. The officer of the watch confirms each station by radio before the deck crew is called.",
            tides.IsLive ? $"live at {Hhmm(tides.FetchedAt)}" : "tide model, gauge offline",
            Scene(v, tides),
            Stations(v, selected),
            cards,
            n == 0 ? "all placed" : $"{n} waiting",
            foot,
            cards.Any(c => c.Fits),
            Inspect(selected, choice, plan, night));
    }

    // ------------------------------------------------------------ header

    private static string When(VoyageState v)
    {
        var now = v.Now;
        var bridge = v.Current(Lane.Bridge);
        var doing = bridge is { ToNm: not null }
            ? $"steaming to {bridge.Station}"
            : bridge is not null
                ? "hove to"
                : Voyage.StationAt(Voyage.ShipNm(v.Activities, now)) is { } at ? $"on station {at}" : "between stations";
        var front = v.Night.Front;
        var frontText = now < front.Start
            ? $"{front.Direction} front due {Hhmm(front.Start)}"
            : now < front.End ? $"{front.Direction} front until {Hhmm(front.End)}" : $"{front.Direction} front passed";
        return $"{now.ToString("dddd d MMMM", Inv)}, {Hhmm(now)} · {doing} · {frontText}";
    }

    // ------------------------------------------------------------ timeline

    public static TimelineScene Scene(VoyageState v, TideSeries tides)
    {
        var night = v.Night;
        var sunrise = night.Fraction(night.Sunrise);
        var sun = ImmutableList.Create(new Shade(0, sunrise, false), new Shade(sunrise, 1 - sunrise, true));

        var bands = night.Segments
            .Select(s => new BandMark(s.Id, night.Fraction(s.Start), night.Fraction(s.End) - night.Fraction(s.Start), s.Kind,
                s.Kind == SegmentKind.Open ? "" : s.Label))
            .ToImmutableList();

        var ticks = Enumerable.Range(0, VoyageNight.SpanMinutes / 120 + 1)
            .Select(i => night.Start.AddHours(2 * i))
            .Select(t => new TickMark(night.Fraction(t), t.Hour == 0 ? t.ToString("ddd", Inv) : t.ToString("HH", Inv), t.Hour == 0))
            .ToImmutableList();

        // Observed water up to now where the gauge has it, the prediction after and wherever the gauge lags; the model
        // stands in for both offline.
        var predicted = tides.Predicted.Count > 0 ? tides.Predicted : (IReadOnlyList<TidePoint>)[];
        var observed = tides.Observed.Count > 1 ? tides.Observed : predicted;
        var observedUntil = observed.Count > 0 ? observed[^1].Time : DateTimeOffset.MinValue;
        var past = new List<LevelSample>();
        var future = new List<LevelSample>();
        for (var m = 0; m <= VoyageNight.SpanMinutes; m += 6)
        {
            var t = night.Start.AddMinutes(m);
            var f = night.Fraction(t);
            if (t <= v.Now)
            {
                past.Add(new LevelSample(f, Voyage.LevelAt(t <= observedUntil ? observed : predicted, t)));
            }
            if (t >= v.Now.AddMinutes(-6))
            {
                future.Add(new LevelSample(f, Voyage.LevelAt(predicted, t)));
            }
        }

        var plan = v.NightPlan.ToList();
        var rams = plan.Where(a => a.Lane == Lane.Deck)
            .Select(a => new RamMark(night.Fraction(a.Start), Math.Max(0.013, night.Fraction(a.End) - night.Fraction(a.Start)),
                a.StateAt(v.Now) == ActivityState.Done, !Voyage.IsSunUp(a.Start)))
            .ToImmutableList();
        var chips = plan
            .Select(a => new LaneChip(a.Lane, night.Fraction(a.Start), night.Fraction(a.End) - night.Fraction(a.Start),
                a.Short.Length > 0 ? a.Short : a.Title, a.Lane == Lane.Deck ? a.Station : "",
                a.StateAt(v.Now) switch { ActivityState.Done => ChipTone.Done, ActivityState.Now => ChipTone.Now, _ => ChipTone.Planned }))
            .ToImmutableList();

        return new TimelineScene(sun, sunrise, $"sunrise {Hhmm(night.Sunrise)}", bands, ticks, past.ToImmutableList(), future.ToImmutableList(),
            night.IsNowInside ? night.Fraction(v.Now) : -1, $"Now {Hhmm(v.Now)}", rams, chips);
    }

    // ------------------------------------------------------------ cursor

    public static CursorView At(VoyageState v, TideSeries tides, TimeCursor cursor)
    {
        var night = v.Night;
        var t = CursorTime(night, cursor);
        var series = tides.Predicted.Count > 0 ? tides.Predicted : tides.Observed;
        var level = Voyage.LevelAt(series, t);
        var rate = Voyage.TidePhase(tides.Extremes, t).Rate;
        var current = Voyage.CurrentKnots(tides.Extremes, t);
        var (dir, kn) = Voyage.Wind(night.Start, t);
        var seg = night.SegmentAt(t);
        var nm = Voyage.ShipNm(v.Activities, t);
        var station = Voyage.StationAt(nm);
        return new CursorView(
            night.Fraction(t),
            cursor.Live,
            (t - night.Start).TotalMinutes,
            Hhmm(t),
            t.ToString("dddd d MMMM", Inv),
            $"{level.ToString("0.0", Inv)} m",
            rate > 0.15 ? " rising" : rate < -0.15 ? " falling" : " turning",
            current.ToString("0.0", Inv),
            $"kn {(current < 1 ? "slack" : rate > 0 ? "flood" : "ebb")}",
            $"{dir} {kn}",
            Voyage.LightAt(t).ToString(),
            seg.Kind != SegmentKind.Front,
            Math.Clamp((nm - LineFrom) / (LineTo - LineFrom), 0, 1),
            station is not null
                ? $"Ship on station {station} at {Hhmm(t)}"
                : $"Ship steaming, {nm.ToString("0.0", Inv)} nm at {Hhmm(t)}");
    }

    /// <summary>The jumps under the conditions: now (null follows the clock), the night's LW slack, an hour into the front, sunrise.</summary>
    public static DateTimeOffset? Jump(VoyageNight night, string which)
    {
        switch (which)
        {
            case "Now":
                return null;
            case "LW slack":
                var lw = night.Segments.FirstOrDefault(s => s.Label == "LW slack" && s.End > night.Now)
                         ?? night.Segments.FirstOrDefault(s => s.Label == "LW slack");
                return lw is null ? night.Start : lw.Start + (lw.End - lw.Start) / 2;
            case "Front":
                return night.Front.Start.AddHours(1);
            case "Sunrise":
                return night.Sunrise;
            default:
                return null;
        }
    }

    // ------------------------------------------------------------ along the line

    private static ImmutableList<StationMark> Stations(VoyageState v, string selected)
    {
        var shipNow = Voyage.ShipNm(v.Activities, v.Now);
        return Voyage.Stations
            .Select(s =>
            {
                var jobs = Voyage.Jobs.Where(j => j.Station == s.Name).ToList();
                var queued = jobs.Any(j => v.Queue.Contains(j.Id));
                var worked = jobs.Count > 0 && jobs.All(j => v.NightPlan.Any(a => a.JobId == j.Id && a.End <= v.Now));
                var done = jobs.Count == 0 ? s.Nm <= shipNow + 0.05 : worked;
                var state = done ? StationState.Done : queued ? StationState.Queued : jobs.Count > 0 ? StationState.Planned : StationState.None;
                var aria = s.Name + state switch
                {
                    StationState.Done => ", sampled",
                    StationState.Planned => ", planned",
                    StationState.Queued => ", waiting for a window",
                    _ => "",
                };
                return new StationMark(s.Name, (s.Nm - LineFrom) / (LineTo - LineFrom), state, jobs.Any(j => j.Id == selected), aria);
            })
            .ToImmutableList();
    }

    /// <summary>What picking a station on the section does: open its first queued job, or say why not.</summary>
    public static (string? JobId, string Message) PickStation(VoyageState v, string station)
    {
        var jobs = Voyage.Jobs.Where(j => j.Station == station).ToList();
        var queued = jobs.FirstOrDefault(j => v.Queue.Contains(j.Id));
        if (queued is not null)
        {
            return (queued.Id, "");
        }
        return jobs.Count > 0
            ? (null, $"{station} is already on the plan")
            : (null, $"{station} was sampled earlier on this leg");
    }

    // ------------------------------------------------------------ queue

    public static IImmutableList<string> NeedsOf(StationJob j)
    {
        var needs = new List<string>();
        if (j.Needs.Slack)
        {
            needs.Add("Slack water");
        }
        needs.Add($"Wind < {j.Needs.Wind} kn");
        if (j.Needs.Daylight)
        {
            needs.Add("Daylight");
        }
        return needs.ToImmutableList();
    }

    private static QueueCard Card(StationJob j, IReadOnlyList<Activity> plan, VoyageNight night, string selected)
    {
        var best = Voyage.FirstFit(j, plan, night);
        var fitText = best is null ? "No window tonight" : $"First fit: {best.Segment.ShortLabel}, {Hhmm(best.Fit.Start)}";
        var segments = night.Segments
            .Select(s =>
            {
                var fit = Voyage.Evaluate(j, s, plan, night);
                return new SegmentFit(s.Id, night.Fraction(s.Start), night.Fraction(s.End) - night.Fraction(s.Start), fit.Fits, s.End > night.Now,
                    fit.Fits ? night.Fraction(fit.Start) : 0, fit.Fits ? night.Fraction(fit.End) : 0,
                    fit.Fits ? $"Fits · {Hhmm(fit.Start)}–{Hhmm(fit.End)}" : fit.Reason,
                    fit.Fits ? $"Fits · {s.ShortLabel}, {Hhmm(fit.Start)}" : fit.Reason);
            })
            .ToImmutableList();
        var aria = $"{j.Station} {j.Title}, {j.Minutes} minutes. "
                   + (best is null ? "No window tonight." : $"First fit at {Hhmm(best.Fit.Start)}.")
                   + " Press Enter to choose a window.";
        return new QueueCard(j.Id, j.Station, j.Title, NeedsOf(j), $"{j.Minutes} min", best is not null, fitText, j.Id == selected, aria, segments);
    }

    /// <summary>The first-fit option's segment, or "" when nothing fits: what opening a job selects.</summary>
    public static string FirstChoice(StationJob job, IEnumerable<Activity> plan, VoyageNight night)
        => Voyage.FirstFit(job, plan, night)?.Segment.Id ?? "";

    // ------------------------------------------------------------ inspector

    private static Inspector Inspect(string selected, string choice, IReadOnlyList<Activity> plan, VoyageNight night)
    {
        if (selected.Length == 0 || Voyage.Jobs.All(j => j.Id != selected))
        {
            return Inspector.Closed;
        }
        var j = Voyage.Job(selected);
        var needs = new List<NeedRow>();
        if (j.Needs.Slack)
        {
            needs.Add(new NeedRow(NeedIcon.Water, "Slack water, current under 1 kn" + (j.Needs.StartOnly ? " when the release fires" : "")));
        }
        needs.Add(new NeedRow(NeedIcon.Wind, $"Wind under {j.Needs.Wind} kn on deck"));
        if (j.Needs.Daylight)
        {
            needs.Add(new NeedRow(NeedIcon.Sun, $"Daylight, after sunrise at {Hhmm(night.Sunrise)}"));
        }

        var options = Voyage.Options(j, plan, night);
        var chosen = options.FirstOrDefault(o => o.Segment.Id == choice && o.Fit.Fits);
        var rows = options
            .Select(o => new OptionRow(
                o.Segment.Id,
                o.Segment.Label,
                o.Fit.Fits
                    ? $"{Hhmm(o.Fit.Start)}–{Hhmm(o.Fit.Start.AddMinutes(j.Minutes))}"
                    : $"{Hhmm(o.Segment.Start > night.Now ? o.Segment.Start : night.Now)}–{Hhmm(o.Segment.End)}",
                o.Fit.Fits ? (o.Fit.HasWarning ? "Fits, crosses a watch change" : "Fits") : o.Fit.Reason,
                o.Fit.Fits,
                o.Segment.Id == choice))
            .ToImmutableList();

        return new Inspector(
            true,
            j.Id,
            j.Title,
            $"{j.Station} · {j.Depth} · {j.Minutes} min",
            needs.ToImmutableList(),
            rows,
            chosen?.Fit.Warning ?? "",
            chosen is not null,
            chosen is not null ? $"Place at {Hhmm(chosen.Fit.Start)}" : "No window fits tonight",
            j.Gear,
            j.Crew,
            j.Note);
    }

    // ------------------------------------------------------------ toasts

    public static string Placed(StationJob job, Segment seg, DateTimeOffset start)
        => $"{job.Short} placed in {seg.ShortLabel}, {Hhmm(start)}–{Hhmm(start.AddMinutes(job.Minutes))}";

    public static string PlacedAll(int count) => $"{count} {(count > 1 ? "stations" : "station")} placed at their first fit";

    public static string Undone(IReadOnlyList<Placement> batch)
        => batch.Count > 1 ? $"{batch.Count} stations are back in the queue" : $"{Voyage.Job(batch[0].JobId).Station} is back in the queue";

    public static string Refused(StationJob job, string reason)
        => $"{job.Station} can’t go there: {(reason.Length > 0 ? char.ToLowerInvariant(reason[0]) + reason[1..] : reason)}";

    private static string Hhmm(DateTimeOffset t) => t.ToString("HH:mm", Inv);
}
