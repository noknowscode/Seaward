using System.Globalization;

namespace UnoSurvey.Presentation;

// Display records the pages bind to. Builders are pure so the tests can drive them.

public record ClockView(string DateLine, string ShortDateLine, string Time, string ZoneLine, string Gauge);

public record WatchRow(string Name, string Hours, bool IsActive);

public partial record PlanRow(PlanEvent Job, bool IsDone, bool IsNext, bool IsFirst, bool IsLast)
{
    public string Id => Job.Id;
    public string TimeText => Job.Time.ToString("HH:mm", CultureInfo.InvariantCulture);
    public string Title => Job.Title;
    public string Detail => Job.Detail;
    public string Where => Job.Logged ? $"Logged · {Job.Station}" : Job.Station;
    public string SubId => Job.Id;
    public bool IsLogged => Job.Logged;
    public bool IsSlack => !Job.Logged && Job.Window is WindowKind.HighSlack or WindowKind.LowSlack;
    public bool IsFront => !Job.Logged && Job.Window is WindowKind.BeforeFront;
    public string WindowLabel => Boards.WindowChip(Job.Window);
    public string ToggleName => IsDone ? $"Mark not done: {Title}" : $"Mark done: {Title}";
    public string ChipName => $"{WindowLabel} window for {Title}. Open working windows";
}

public partial record PlanGroupView(int Key, string Title, string DateText, string CountText, bool IsCollapsed, IImmutableList<PlanRow> Rows)
{
    public string HeaderName => IsCollapsed ? $"Expand {Title}, {CountText}" : $"Collapse {Title}, {CountText}";
    public double ChevronAngle => IsCollapsed ? -90 : 0;
}

public record PlanBoard(
    IImmutableList<PlanGroupView> Groups,
    int ToDo,
    string Summary,
    string ToggleAllLabel,
    string FilterLabel,
    PlanEvent? Next)
{
    public bool IsEmpty => Groups.Count == 0;
    public bool HasFilter => FilterLabel.Length > 0;
}

public record NextStop(string Station, string Countdown, string Brief, string Eta, bool HasStop)
{
    public static readonly NextStop None = new("—", "", "Nothing left on the plan", "—", false);
}

public record TideChartData(
    TideSeries Series,
    IImmutableList<WorkWindow> Windows,
    IImmutableList<PlanEvent> Events,
    ImmutableHashSet<string> Done,
    WeatherFront Front,
    DateTimeOffset Now,
    DateTimeOffset From,
    DateTimeOffset To,
    string Gauge)
{
    public bool IsLive => Series.IsLive;

    public string Meta => Series.IsLive
        ? $"Rimouski gauge, live at {Series.FetchedAt:HH:mm} · the next 24 hours of water and work"
        : "Rimouski tide model, gauge offline · the next 24 hours of water and work";
}

public record WindowRow(string StartText, string EndText, string Title, string Detail, string Status, bool IsOpen, WindowKind Kind)
{
    public bool IsLimited => Kind == WindowKind.WeatherLimited;
    public bool HasEnd => EndText.Length > 0;
}

public record WindowsBoard(IImmutableList<WindowRow> Rows, string Summary);

public partial record CastRow(Cast Cast, string WhenText)
{
    public string Id => Cast.Id;
    public bool IsPassed => Cast.Qc == QcStatus.Passed;
    public bool IsSuspect => Cast.Qc == QcStatus.Suspect;
    public bool IsAwaiting => Cast.Qc == QcStatus.Awaiting;
    public string StatusText => Cast.Qc switch
    {
        QcStatus.Passed => "Passed",
        QcStatus.Suspect => $"Suspect at {Cast.SuspectDepth} m",
        _ => "Awaiting QC",
    };
}

public record LineBoard(
    SurveyLine Line,
    IImmutableList<CastRow> Casts,
    string Meta,
    string ProgressText,
    string NextText,
    string EchoCaption,
    bool IsEcho)
{
    public double Progress => Line.Progress;
    public bool IsTemp => !IsEcho;

    /// <summary>The section chart's track: 0 = temperature, 1 = echogram.</summary>
    public int Mode => IsEcho ? 1 : 0;
}

public static class Boards
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static readonly IReadOnlyDictionary<string, double> StationNm = new Dictionary<string, double>
    {
        ["P-12"] = 48.0,
        ["P-13"] = 57.6,
        ["M-3"] = 52.3,
    };

    public static string WindowChip(WindowKind k) => k switch
    {
        WindowKind.BeforeFront => "Before front",
        WindowKind.HighSlack => "HW slack",
        WindowKind.LowSlack => "LW slack",
        _ => "Weather-limited",
    };

    public static string Upper(string s) => s.ToUpperInvariant();

    // ------------------------------------------------------------ clock

    public static ClockView Clock(DateTimeOffset now, TimeZoneInfo zone)
    {
        var date = now.ToString("dddd d MMMM yyyy", Inv).ToUpperInvariant();
        var shortDate = now.ToString("ddd d MMM", Inv).ToUpperInvariant();
        var zoneLine = $"{ClockText.ZoneAbbrev(zone, now)} · {now.UtcDateTime:HH:mm} UTC";
        return new ClockView($"{date} · LEG 2, DAY 4 OF 9", $"{shortDate} · LEG 2, DAY 4", now.ToString("HH:mm", Inv), zoneLine, $"Rimouski gauge · {now:HH:mm}");
    }

    public static IImmutableList<WatchRow> Watches(DateTimeOffset now)
    {
        static string Span(int a, int b) => $"{a % 24:00}–{b % 24:00}";
        var bridge = now.Hour / 4 * 4;
        var science = now.Hour / 6 * 6;
        return ImmutableList.Create(
            new WatchRow("Bridge", Span(bridge, bridge + 4), true),
            new WatchRow("Science", Span(science, science + 6), true),
            new WatchRow("Deck, next", Span(bridge + 4, bridge + 8), false));
    }

    // ------------------------------------------------------------ plan

    public static IImmutableList<PlanEvent> AllEvents(DayPlan plan, IEnumerable<PlanEvent> added)
        => plan.Events.Concat(added).OrderBy(e => e.Time).ToImmutableList();

    public static bool Matches(PlanEvent e, SavedView view, string query)
    {
        var inView = view switch
        {
            SavedView.SlackOnly => e.Window is WindowKind.HighSlack or WindowKind.LowSlack,
            SavedView.BeforeFront => e.Window is WindowKind.BeforeFront && !e.Logged,
            _ => true,
        };
        if (!inView)
        {
            return false;
        }
        query = query.Trim();
        return query.Length == 0
            || e.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
            || e.Detail.Contains(query, StringComparison.OrdinalIgnoreCase)
            || e.Station.Contains(query, StringComparison.OrdinalIgnoreCase)
            || e.Id.StartsWith(query, StringComparison.OrdinalIgnoreCase);
    }

    public static string ViewLabel(SavedView v) => v switch
    {
        SavedView.SlackOnly => "Slack water only",
        SavedView.BeforeFront => "Before the front",
        SavedView.AwaitingQc => "Awaiting QC",
        _ => "",
    };

    public static PlanBoard Plan(
        DayPlan plan,
        IEnumerable<PlanEvent> added,
        ImmutableHashSet<string> done,
        ImmutableHashSet<string> collapsed,
        SavedView view,
        string query)
    {
        var all = AllEvents(plan, added);
        var next = all.FirstOrDefault(e => !done.Contains(e.Id));
        var toDo = all.Count(e => !done.Contains(e.Id));
        var planView = view == SavedView.AwaitingQc ? SavedView.None : view;
        var shown = all.Where(e => Matches(e, planView, query)).ToList();

        var groups = shown
            .GroupBy(e => PlanBuilder.GroupKey(e.Time, plan.Anchor))
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var items = g.ToList();
                var rows = items.Select((e, i) => new PlanRow(e, done.Contains(e.Id), next is not null && e.Id == next.Id, i == 0, i == items.Count - 1))
                    .ToImmutableList();
                var open = rows.Count(r => !r.IsDone);
                var first = PlanBuilder.GroupDate(items[0].Time);
                return new PlanGroupView(
                    g.Key,
                    PlanBuilder.GroupTitle(g.Key),
                    first.ToString("ddd d MMM", Inv).ToUpperInvariant(),
                    open == 0 ? "all done" : $"{open} to do",
                    collapsed.Contains(g.Key.ToString(Inv)),
                    rows);
            })
            .ToImmutableList();

        var filterLabel = (planView, query.Trim()) switch
        {
            (SavedView.None, "") => "",
            (SavedView.None, var q) => $"Matching “{q}”",
            (var v, "") => ViewLabel(v),
            (var v, var q) => $"{ViewLabel(v)} · “{q}”",
        };
        var summary = toDo == 0
            ? "All done · the windows are yours"
            : filterLabel.Length > 0
                ? $"{shown.Count} of {all.Count} shown · {toDo} to do"
                : $"{toDo} to do · each fits a window";
        var allCollapsed = groups.Count > 0 && groups.All(g => g.IsCollapsed);
        return new PlanBoard(groups, toDo, summary, allCollapsed ? "Expand all" : "Collapse all", filterLabel, next);
    }

    public static NextStop Next(PlanEvent? next, DateTimeOffset now, SurveyLine? line)
    {
        if (next is null)
        {
            return NextStop.None;
        }
        var until = next.Time - now;
        var countdown = until <= TimeSpan.Zero ? "due now" : $"in {ClockText.Span(until)}";
        var eta = next.Time.ToString("HH:mm", Inv);
        var brief = next.Brief;
        if (line is not null && StationNm.TryGetValue(next.Station, out var nm))
        {
            brief += $" · {Math.Max(0, nm - line.ShipNm).ToString("0.0", Inv)} nm";
        }
        return new NextStop(next.Station, countdown, $"{brief} · ETA {eta}", eta, true);
    }

    // ------------------------------------------------------------ windows

    public static TideChartData Chart(TideSeries series, DayPlan plan, IEnumerable<PlanEvent> added, ImmutableHashSet<string> done, DateTimeOffset now)
    {
        var (from, to) = TideService.Span(now);
        var windows = WindowBuilder.Build(series.Extremes, plan.Front, from, to);
        var gauge = series.IsLive
            ? $"Rimouski gauge · {series.FetchedAt:HH:mm}"
            : "Tide model · gauge offline";
        return new TideChartData(series, windows, AllEvents(plan, added), done, plan.Front, now, from, to, gauge);
    }

    public static WindowsBoard Windows(TideChartData chart)
    {
        var now = chart.Now;
        var front = chart.Front;
        var events = chart.Events.Where(e => !chart.Done.Contains(e.Id) && !e.Logged).ToList();
        var rows = new List<WindowRow>();

        if (now < front.Start)
        {
            var ids = events.Where(e => e.Window == WindowKind.BeforeFront && e.Time < front.Start).Select(e => e.Id).ToList();
            rows.Add(new WindowRow("Now", "", "Before the front",
                ids.Count == 0 ? "Open deck until the front" : $"Events {string.Join(" · ", ids)}",
                "Open", true, WindowKind.BeforeFront));
        }

        foreach (var w in chart.Windows.Where(w => w.End > now && w.Start < chart.To))
        {
            if (w.Kind is WindowKind.HighSlack or WindowKind.LowSlack)
            {
                if (!WindowBuilder.IsUsableSlack(w, front))
                {
                    continue;
                }
                var inside = events.Where(e => w.Contains(e.Time)).ToList();
                var prefix = w.Start.Date != now.Date ? w.Start.ToString("ddd", Inv) + " · " : "";
                var detail = inside.Count == 0
                    ? prefix + "No job planned"
                    : prefix + string.Join(" · ", inside.Select(e => $"{e.Id} {Lower(e.Title)}"));
                rows.Add(new WindowRow(w.Start.ToString("HH:mm", Inv), w.End.ToString("HH:mm", Inv),
                    w.Kind == WindowKind.HighSlack ? "High-water slack" : "Low-water slack",
                    detail, Status(w, now), w.Contains(now), w.Kind));
            }
            else if (w.Kind == WindowKind.WeatherLimited)
            {
                rows.Add(new WindowRow(w.Start.ToString("HH:mm", Inv), w.End.ToString("HH:mm", Inv), "Weather-limited",
                    $"{front.Direction} {front.Wind} · no deck work", Status(w, now), w.Contains(now), w.Kind));
            }
        }

        var open = rows.Count(r => r.Kind != WindowKind.WeatherLimited);
        return new WindowsBoard(rows.OrderBy(r => r.StartText == "Now" ? 0 : 1).ToImmutableList(), $"{open} workable · {chart.Gauge}");
    }

    private static string Status(WorkWindow w, DateTimeOffset now)
        => w.Contains(now) ? "Open" : $"in {ClockText.Span(w.Start - now)}";

    private static string Lower(string title)
        => title.Length > 1 && char.IsUpper(title[0]) && !char.IsUpper(title[1]) ? char.ToLowerInvariant(title[0]) + title[1..] : title;

    // ------------------------------------------------------------ line

    public static LineBoard Line(SurveyLine line, PlanEvent? next, bool echo, DateTimeOffset echoStart)
    {
        var casts = line.Casts
            .OrderByDescending(c => c.DistanceNm)
            .Select(c => new CastRow(c, $"{c.Time.ToString("HH:mm MMM d", Inv)} · to {c.MaxDepth} m"))
            .ToImmutableList();
        var latest = line.Latest;
        var pct = (int)Math.Round(line.Progress * 100);
        var progress = latest is null
            ? $"ship at {line.ShipNm.ToString("0.0", Inv)} nm"
            : $"{latest.Id} done · ship at {line.ShipNm.ToString("0.0", Inv)} nm";
        var nextPlanned = line.Planned.FirstOrDefault();
        var nextText = nextPlanned is null
            ? "Line complete"
            : next is not null && next.Station == nextPlanned.Id
                ? $"Next {nextPlanned.Id} · {next.Time.ToString("HH:mm", Inv)}"
                : $"Next {nextPlanned.Id}";
        var meta = $"{pct}% run · {line.Casts.Count} casts done, {line.Planned.Count} planned";
        return new LineBoard(line, casts, meta, progress, nextText,
            $"38 kHz since {echoStart.ToString("HH:mm MMM d", Inv)}", echo);
    }
}
