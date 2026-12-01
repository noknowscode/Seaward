namespace UnoSurvey.Services;

/// <summary>Sample forecast: a NW front arrives about nine hours into the session and blows through the night.</summary>
public static class Forecast
{
    public static WeatherFront FrontFor(DateTimeOffset anchor)
    {
        var start = ClockText.TruncateToHour(anchor).AddHours(9);
        return new WeatherFront(start, start.AddHours(9), "NW", "25–30 kn");
    }
}

/// <summary>Working windows: slack water ±30 min around each high and low, the run before the front, and the weather-limited band.</summary>
public static class WindowBuilder
{
    public static readonly TimeSpan SlackHalfWidth = TimeSpan.FromMinutes(30);

    public static IImmutableList<WorkWindow> Build(IEnumerable<TideExtreme> extremes, WeatherFront front, DateTimeOffset from, DateTimeOffset to)
    {
        var list = new List<WorkWindow>();
        foreach (var e in extremes)
        {
            var w = new WorkWindow(
                e.Kind == TideKind.High ? WindowKind.HighSlack : WindowKind.LowSlack,
                e.Time - SlackHalfWidth,
                e.Time + SlackHalfWidth,
                e.Time);
            if (w.End > from && w.Start < to)
            {
                list.Add(w);
            }
        }
        if (front.Start > from)
        {
            list.Add(new WorkWindow(WindowKind.BeforeFront, from, front.Start));
        }
        list.Add(new WorkWindow(WindowKind.WeatherLimited, front.Start, front.End));
        return list.OrderBy(w => w.Start).ToImmutableList();
    }

    /// <summary>Slack windows the deck can use: not swallowed by the weather band.</summary>
    public static bool IsUsableSlack(WorkWindow w, WeatherFront front)
        => w.Kind is WindowKind.HighSlack or WindowKind.LowSlack
           && (w.Peak ?? w.Start) is var p && (p < front.Start || p >= front.End);
}

/// <summary>
/// Builds the day's plan once, against the session start and the tide extremes.
/// Times follow the same rules a mate would use: CTD on arrival at P-12, the plankton haul at the next slack,
/// the transit before the front, secure the deck half an hour ahead of it, recover the mooring at the first slack after it.
/// </summary>
public static class PlanBuilder
{
    public static DayPlan Build(DateTimeOffset anchor, IReadOnlyList<TideExtreme> extremes)
    {
        var front = Forecast.FrontFor(anchor);
        var events = new List<PlanEvent>();

        var ctd = ClockText.RoundUp(anchor.AddMinutes(75), 5);
        events.Add(new PlanEvent("", ctd, "CTD and rosette", "P-12 · cast to 105 m", "P-12", WindowKind.BeforeFront) { Brief = "CTD to 105 m" });

        var slack = extremes
            .Where(e => e.Time >= ctd.AddMinutes(45) && e.Time <= front.Start.AddHours(-2))
            .OrderBy(e => e.Time)
            .FirstOrDefault();
        var net = slack is null
            ? ClockText.RoundUp(ctd.AddMinutes(95), 5)
            : ClockText.Round(slack.Time, 5).AddMinutes(10);
        var netWindow = slack is null ? WindowKind.BeforeFront : slack.Kind == TideKind.High ? WindowKind.HighSlack : WindowKind.LowSlack;
        events.Add(new PlanEvent("", net, "Plankton net", "P-12 · vertical haul", "P-12", netWindow) { Brief = "Plankton net" });

        var run = ClockText.RoundUp(net.AddMinutes(90), 30);
        var runLatest = front.Start.AddMinutes(-150);
        if (run > runLatest)
        {
            run = ClockText.RoundUp(net.AddMinutes(30), 5);
        }
        events.Add(new PlanEvent("", run, "Run SL-04 to P-13", "Echosounder and ADCP logging", "P-13", WindowKind.BeforeFront) { Brief = "Transit, logging" });

        events.Add(new PlanEvent("", front.Start.AddMinutes(-30), "Secure deck, heave to",
            $"Near P-13 · {front.Direction} front at {front.Start:HH:mm}", "P-13", WindowKind.BeforeFront) { Brief = "Heave to" });

        var after = extremes.Where(e => e.Time >= front.End.AddMinutes(30)).OrderBy(e => e.Time).FirstOrDefault();
        var moor = after is null
            ? ClockText.RoundUp(front.End.AddHours(3), 5)
            : ClockText.Round(after.Time, 5).AddMinutes(-10);
        var moorWindow = after is null ? WindowKind.BeforeFront : after.Kind == TideKind.High ? WindowKind.HighSlack : WindowKind.LowSlack;
        events.Add(new PlanEvent("", moor, "Recover mooring M-3", "Acoustic release · about 2 h", "M-3", moorWindow) { Brief = "Mooring M-3" });

        return new DayPlan(anchor, Number(events, anchor), front);
    }

    /// <summary>Ids are "group.index": 1 = today, 2 = tonight, 3 = tomorrow…</summary>
    public static IImmutableList<PlanEvent> Number(IEnumerable<PlanEvent> events, DateTimeOffset anchor)
    {
        var ordered = events.OrderBy(e => e.Time).ToList();
        var result = ImmutableList.CreateBuilder<PlanEvent>();
        var groupKeys = ordered.Select(e => GroupKey(e.Time, anchor)).Distinct().ToList();
        foreach (var e in ordered)
        {
            if (e.Id.Length > 0 && e.Id[0] == '+')
            {
                result.Add(e);
                continue;
            }
            var key = GroupKey(e.Time, anchor);
            var g = groupKeys.IndexOf(key) + 1;
            var n = result.Count(r => r.Id.StartsWith($"{g}.", StringComparison.Ordinal)) + 1;
            result.Add(e with { Id = $"{g}.{n}" });
        }
        return result.ToImmutable();
    }

    /// <summary>
    /// Watch-day grouping: day offset ×2, +1 for the night (18:00 to 06:00 belongs to the evening it started on),
    /// so a 01:45 haul sits under TONIGHT, not TOMORROW.
    /// </summary>
    public static int GroupKey(DateTimeOffset t, DateTimeOffset anchor)
    {
        var shifted = t.AddHours(-6);
        var anchorDay = anchor.AddHours(-6).Date;
        var day = (shifted.Date - anchorDay).Days;
        return day * 2 + (shifted.Hour >= 12 ? 1 : 0);
    }

    /// <summary>The calendar day a group is labelled with (the evening a night started on).</summary>
    public static DateTimeOffset GroupDate(DateTimeOffset t) => t.AddHours(-6);

    public static string GroupTitle(int key) => key switch
    {
        0 => "TODAY",
        1 => "TONIGHT",
        2 => "TOMORROW",
        3 => "TOMORROW NIGHT",
        _ => "LATER",
    };

    /// <summary>Where a new job fits: the next usable window starting at least 15 min from now.</summary>
    public static (DateTimeOffset Time, WindowKind Window) NextSlot(DateTimeOffset now, IEnumerable<WorkWindow> windows, WeatherFront front)
    {
        var earliest = now.AddMinutes(15);
        foreach (var w in windows.OrderBy(w => w.Start))
        {
            if (!w.IsWorkable || w.End <= earliest)
            {
                continue;
            }
            if (w.Kind is WindowKind.HighSlack or WindowKind.LowSlack && !WindowBuilder.IsUsableSlack(w, front))
            {
                continue;
            }
            var t = ClockText.RoundUp(w.Start > earliest ? w.Start : earliest, 5);
            if (t < w.End)
            {
                return (t, w.Kind);
            }
        }
        return (ClockText.RoundUp(front.End.AddMinutes(30), 5), WindowKind.BeforeFront);
    }
}
