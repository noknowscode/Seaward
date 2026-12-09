namespace UnoSurvey.Presentation;

// What the water timeline draws, shared by Today and the night plan. Positions are fractions of the drawn span.

/// <summary>How a lane chip reads: Plain (a day's planned work), Planned (ringed: tonight's plan, or Today's next job), Now, Done.</summary>
public enum ChipTone { Plain, Planned, Now, Done }

/// <summary>A strip of the light row: dark before sunrise, lit after.</summary>
public sealed record Shade(double Left, double Width, bool Lit);

/// <summary>A tide segment as drawn: slack and front bands carry a tag, open water does not.</summary>
public sealed record BandMark(string SegmentId, double Left, double Width, SegmentKind Kind, string Tag);

public sealed record TickMark(double Left, string Label, bool Day);

/// <summary>Water level at a fraction of the span.</summary>
public sealed record LevelSample(double F, double Level);

/// <summary>An activity on a lane. LongLabel and ShortLabel are the label candidates; the canvas fits one inside or beside the chip.</summary>
public sealed record LaneChip(Lane Lane, double Left, double Width, string LongLabel, string ShortLabel, ChipTone Tone);

/// <summary>A deck job's restricted-ability signal on the signal row. Lights at night, shapes by day.</summary>
public sealed record RamMark(double Left, double Width, bool Done, bool Lights);

/// <summary>A high or low water label on the curve ("HW 08:35 3.9 m"). After: it sits just right of the now line.</summary>
public sealed record ExtremeMark(double Left, double Level, bool High, string Text, string Height, bool After);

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
    IImmutableList<LaneChip> Chips,
    IImmutableList<ExtremeMark> Extremes)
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
