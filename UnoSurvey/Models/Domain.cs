namespace UnoSurvey.Models;

// ---------------------------------------------------------------- tide

public record TidePoint(DateTimeOffset Time, double Level);

public enum TideKind { High, Low }

public record TideExtreme(DateTimeOffset Time, double Level, TideKind Kind);

public enum TideSource { Live, Model }

/// <summary>
/// Water levels at the Rimouski gauge (metres above chart datum).
/// Observed runs up to now; Predicted covers the whole chart span.
/// </summary>
public record TideSeries(
    string Station,
    IImmutableList<TidePoint> Observed,
    IImmutableList<TidePoint> Predicted,
    IImmutableList<TideExtreme> Extremes,
    TideSource Source,
    DateTimeOffset FetchedAt)
{
    public bool IsLive => Source == TideSource.Live;
}

// ---------------------------------------------------------------- weather and windows

/// <summary>A forecast front: from Start the deck is weather-limited until End.</summary>
public record WeatherFront(DateTimeOffset Start, DateTimeOffset End, string Direction, string Wind);

public enum WindowKind { BeforeFront, HighSlack, LowSlack, WeatherLimited }

/// <summary>A working window: slack water ±30 min, the run before the front, or the weather-limited band.</summary>
public record WorkWindow(WindowKind Kind, DateTimeOffset Start, DateTimeOffset End, DateTimeOffset? Peak = null)
{
    public bool IsWorkable => Kind != WindowKind.WeatherLimited;
    public bool Contains(DateTimeOffset t) => t >= Start && t < End;
}

// ---------------------------------------------------------------- plan

/// <summary>One scheduled job. Group is the leg day (1 = today, 2 = tonight, 3 = tomorrow).</summary>
public partial record PlanEvent(
    string Id,
    DateTimeOffset Time,
    string Title,
    string Detail,
    string Station,
    WindowKind Window,
    bool Logged = false)
{
    /// <summary>Short form for the instrument: "CTD to 105 m".</summary>
    public string Brief { get; init; } = Title;
}

public record DayPlan(DateTimeOffset Anchor, IImmutableList<PlanEvent> Events, WeatherFront Front);

// ---------------------------------------------------------------- navigation

public record NavReading(
    DateTimeOffset Time,
    double Heading,
    double CourseToSteer,
    double SpeedOverGround,
    double Depth,
    string WindFrom,
    double WindKnots)
{
    /// <summary>Always true on a real reading; a binding with no reading yet reads false.</summary>
    public bool IsLive => true;
    public int HeadingRounded => ((int)Math.Round(Heading) % 360 + 360) % 360;
    public bool OnCourse => Math.Abs(Angle.Delta(Heading, CourseToSteer)) <= 5;
    public string HeadingText => HeadingRounded.ToString("000", System.Globalization.CultureInfo.InvariantCulture);
    public string CourseText => $"CTS {((int)Math.Round(CourseToSteer)).ToString("000", System.Globalization.CultureInfo.InvariantCulture)}°";
    public string SogText => SpeedOverGround.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    public string DepthText => Depth.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
    public string WindText => $"{WindFrom} {WindKnots:0}";
    public string CourseState => OnCourse ? "ON COURSE" : "OFF COURSE";
    public string HeadingName => $"Heading {HeadingText} degrees true, {(OnCourse ? "on course" : "off course")}";
}

public static class Angle
{
    /// <summary>Signed smallest difference a − b in degrees (−180, 180].</summary>
    public static double Delta(double a, double b)
    {
        var d = (a - b) % 360;
        if (d > 180) d -= 360;
        if (d <= -180) d += 360;
        return d;
    }
}

// ---------------------------------------------------------------- survey line

public enum QcStatus { Passed, Suspect, Awaiting }

public partial record Cast(string Id, double DistanceNm, int MaxDepth, DateTimeOffset Time, QcStatus Qc, int? SuspectDepth = null);

public partial record PlannedCast(string Id, double DistanceNm);

public record SurveyLine(
    string Name,
    double LengthNm,
    double ShipNm,
    IImmutableList<Cast> Casts,
    IImmutableList<PlannedCast> Planned)
{
    public double Progress => ShipNm / LengthNm;
    public Cast? Latest => Casts.Count == 0 ? null : Casts[^1];
}

public enum TrackView { Temperature, Echogram }
