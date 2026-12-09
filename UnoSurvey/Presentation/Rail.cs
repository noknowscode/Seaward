using System.Globalization;

namespace UnoSurvey.Presentation;

/// <summary>What the hoist card draws on its halyard: nothing, the RAM day shapes or lights, or the steaming lights.</summary>
public enum HoistGlyph { None, RamDay, RamNight, WayNight }

/// <summary>The mast rail: hoist card, queue count, watches at the cursor and the theme switch.</summary>
public record RailView(
    string HoistState,
    string HoistWhy,
    string HoistNext,
    HoistGlyph Glyph,
    string QueueCount,
    string WatchCaption,
    IImmutableList<WatchRow> Watches,
    ThemeChoice Choice,
    bool IsDay)
{
    public bool ShowRamDay => Glyph == HoistGlyph.RamDay;
    public bool ShowRamNight => Glyph == HoistGlyph.RamNight;
    public bool ShowWayNight => Glyph == HoistGlyph.WayNight;

    public string ThemeCaption => Choice switch
    {
        ThemeChoice.Auto => IsDay ? "Day, sun is up" : "Night, sun is down",
        ThemeChoice.Day => "Day, set by you",
        _ => "Night, set by you",
    };

    public ElementTheme AppTheme => IsDay ? ElementTheme.Light : ElementTheme.Dark;

    public string HoistName => $"{HoistState}. {HoistWhy} {HoistNext}";
}

public static class Rails
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static bool IsDayTheme(ThemeChoice choice, DateTimeOffset now)
        => choice switch
        {
            ThemeChoice.Day => true,
            ThemeChoice.Night => false,
            _ => Voyage.IsSunUp(now),
        };

    public static RailView Build(VoyageState v, ThemeChoice choice, TimeCursor cursor)
    {
        var (state, why, next, glyph) = Hoist(v);
        var at = cursor.At ?? v.Now;
        var minutes = (at - v.Night.Start).TotalMinutes;
        var watches = Voyage.Watches
            .Select(w => new WatchRow(w.Name, w.Hours, minutes >= w.From && minutes < w.To))
            .ToImmutableList();
        return new RailView(state, why, next, glyph, v.Queue.Count.ToString(Inv),
            $"On watch at {Hhmm(at)}", watches, choice, IsDayTheme(choice, v.Now));
    }

    /// <summary>
    /// The ship's day shapes or night lights now, and what goes up next. Shapes and lights follow the sun at the ship,
    /// whatever theme the screen is in.
    /// </summary>
    public static (string State, string Why, string Next, HoistGlyph Glyph) Hoist(VoyageState v)
    {
        var now = v.Now;
        var day = Voyage.IsSunUp(now);
        var deck = v.Current(Lane.Deck);
        if (deck is not null)
        {
            var after = v.Activities.FirstOrDefault(a => a.Lane != Lane.Science && a.Start >= deck.End);
            var again = v.Activities.FirstOrDefault(a => a.Lane == Lane.Deck && a.Start >= deck.End);
            var down = after is { Lane: Lane.Bridge } && after.Start - deck.End < TimeSpan.FromMinutes(15)
                ? $"Down at {Hhmm(deck.End)} to {Doing(after)}"
                : $"Down at {Hhmm(deck.End)}";
            var up = again is not null && again.Start - deck.End < TimeSpan.FromHours(3) ? $", up again at {Hhmm(again.Start)}." : ".";
            return ("Restricted in ability to manoeuvre",
                $"{(day ? "Ball, diamond, ball" : "Red, white, red lights")} since {Hhmm(deck.Start)} for the {deck.Short}.",
                down + up,
                day ? HoistGlyph.RamDay : HoistGlyph.RamNight);
        }

        var bridge = v.Current(Lane.Bridge);
        var lights = day ? "No shapes up." : "Masthead light and sidelights.";
        string stateText, doing;
        if (bridge is { ToNm: not null })
        {
            stateText = "Making way";
            var dist = bridge.Title.Split(" · ") is { Length: > 1 } parts ? $", {parts[1]}" : "";
            doing = $"Steaming to {bridge.Station}{dist}.";
        }
        else if (bridge is not null)
        {
            stateText = "Hove to";
            doing = $"Riding out the {v.Night.Front.Direction} front.";
        }
        else
        {
            stateText = "On station";
            var at = Voyage.StationAt(Voyage.ShipNm(v.Activities, now));
            doing = at is null ? "Between stations." : $"Holding at {at}.";
        }

        // Heading for a station with nothing placed there: say so, as the bridge would.
        var target = bridge?.ToNm is not null ? bridge.Station : "";
        var nextDeck = v.Activities.FirstOrDefault(a => a.Lane == Lane.Deck && a.Start >= now && a.Start < v.Night.End.AddHours(6));
        string next;
        if (target.Length > 0 && !v.Activities.Any(a => a.Lane == Lane.Deck && a.Station == target && a.Start >= now && a.Start < now.AddHours(12)))
        {
            next = $"Nothing placed at {target} yet, so nothing goes up.";
        }
        else if (nextDeck is not null)
        {
            next = $"{(Voyage.IsSunUp(nextDeck.Start) ? "Ball, diamond, ball" : "Red, white, red")} go up at {Hhmm(nextDeck.Start)} for the {nextDeck.Short}.";
        }
        else
        {
            next = "Nothing else on deck tonight.";
        }
        return (stateText, $"{lights} {doing}", next, day ? HoistGlyph.None : HoistGlyph.WayNight);
    }

    /// <summary>"steam to M-3" from "Steam to M-3 · 4.8 nm".</summary>
    public static string Doing(Activity a)
    {
        var head = a.Title.Split(" · ")[0];
        return head.Length > 1 ? char.ToLowerInvariant(head[0]) + head[1..] : head;
    }

    public static string Hhmm(DateTimeOffset t) => t.ToString("HH:mm", Inv);
}
