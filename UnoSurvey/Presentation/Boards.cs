using System.Globalization;

namespace UnoSurvey.Presentation;

// Display records the pages bind to. Builders are pure so the tests can drive them.

public record WatchRow(string Name, string Hours, bool IsActive);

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

    // ------------------------------------------------------------ plan

    public static IImmutableList<PlanEvent> AllEvents(DayPlan plan, IEnumerable<PlanEvent> added)
        => plan.Events.Concat(added).OrderBy(e => e.Time).ToImmutableList();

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
