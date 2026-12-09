namespace UnoSurvey.Tests;

/// <summary>
/// The prototype's night: Monday 30 November 2026 from 18:00, now 21:40, high water 20:10, low water 02:20,
/// high water 08:35. The fit rules must land the queue where the Today prototype shows it the next morning.
/// </summary>
public class VoyageTests
{
    private static readonly TimeSpan Est = TimeSpan.FromHours(-5);
    private static DateTimeOffset Nov(int hour, int minute) => new(2026, 11, 30, hour, minute, 0, Est);
    private static DateTimeOffset Dec(int hour, int minute) => new(2026, 12, 1, hour, minute, 0, Est);

    private static readonly DateTimeOffset N0 = Nov(18, 0);
    private static readonly DateTimeOffset Now = Nov(21, 40);

    private static readonly IImmutableList<TideExtreme> Extremes = ImmutableList.Create(
        new TideExtreme(Nov(13, 57), 0.66, TideKind.Low),
        new TideExtreme(Nov(20, 10), 3.95, TideKind.High),
        new TideExtreme(Dec(2, 20), 0.65, TideKind.Low),
        new TideExtreme(Dec(8, 35), 3.95, TideKind.High),
        new TideExtreme(Dec(14, 47), 0.65, TideKind.Low));

    private static VoyageNight NightAt(DateTimeOffset now) => Voyage.Night(N0, now, Extremes);

    private static readonly VoyageNight Night = NightAt(Now);

    private static Segment Seg(string label, int index = 0) => Night.Segments.Where(s => s.Label == label).ElementAt(index);

    private static Activity Placed(string id, DateTimeOffset start) => Voyage.ToActivity(Voyage.Job(id), new Placement(id, N0, start));

    // ------------------------------------------------------------ frame

    [Test]
    public void Plan_day_turns_at_six_in_the_morning()
    {
        Voyage.NightStart(Dec(5, 59)).Should().Be(N0);
        Voyage.NightStart(Dec(6, 0)).Should().Be(Dec(18, 0));
        Voyage.NightStart(Nov(13, 9)).Should().Be(N0);
    }

    [Test]
    public void Sun_rises_after_seven_at_Rimouski_in_December()
    {
        var (rise, set) = Voyage.Sun(Dec(12, 0));
        rise.Should().BeOnOrAfter(Dec(6, 58)).And.BeOnOrBefore(Dec(7, 12));
        set.Should().BeOnOrAfter(Dec(15, 35)).And.BeOnOrBefore(Dec(15, 52));
    }

    [Test]
    public void Light_is_dark_then_twilight_then_daylight()
    {
        var rise = Night.Sunrise;
        Voyage.LightAt(rise.AddMinutes(-90)).Should().Be(Light.Dark);
        Voyage.LightAt(rise.AddMinutes(-20)).Should().Be(Light.Twilight);
        Voyage.LightAt(rise.AddMinutes(20)).Should().Be(Light.Daylight);
    }

    [Test]
    public void Wind_veers_northwest_and_peaks_in_the_front()
    {
        Voyage.Wind(N0, Nov(18, 30)).Should().Be(("SW", 15));
        Voyage.Wind(N0, Dec(4, 0)).Should().Be(("NW", 28));
        Voyage.Wind(N0, Dec(10, 0)).Should().Be(("W", 13));
        Voyage.WindTrend(N0, Dec(6, 30)).Should().Be("easing");
    }

    [Test]
    public void Segments_cut_at_slack_and_the_front()
    {
        Night.Segments.Select(s => (s.Label, s.Start.ToString("HH:mm"), s.End.ToString("HH:mm"))).Should().Equal(
            ("Flood", "18:00", "19:25"),
            ("HW slack", "19:25", "20:55"),
            ("Ebb", "20:55", "01:35"),
            ("LW slack", "01:35", "03:05"),
            ("Flood", "03:05", "03:30"),
            ("Front · NW 25–30 kn", "03:30", "07:00"),
            ("Flood", "07:00", "07:50"),
            ("HW slack", "07:50", "09:20"),
            ("Ebb", "09:20", "12:00"));
        Seg("LW slack").Wind.Should().Be(18);
        Seg("Flood", 1).Wind.Should().Be(22);
        Seg("Front · NW 25–30 kn").Kind.Should().Be(SegmentKind.Front);
    }

    [Test]
    public void Current_is_slack_at_the_turn_and_strongest_between()
    {
        Voyage.CurrentKnots(Extremes, Nov(20, 10)).Should().BeLessThan(0.1);
        Voyage.CurrentKnots(Extremes, Nov(23, 15)).Should().BeGreaterThan(2.3);
        Voyage.TidePhase(Extremes, Nov(23, 15)).Rate.Should().BeLessThan(0, "the tide falls after high water");
    }

    // ------------------------------------------------------------ fit rules, in order

    [Test]
    public void Fit_refuses_a_window_behind_now()
        => Voyage.Evaluate(Voyage.Job("net12"), Seg("Flood"), Night.Program, Night).Reason.Should().Be("Already behind us");

    [Test]
    public void Fit_refuses_open_water_for_a_cast()
        => Voyage.Evaluate(Voyage.Job("ctd12"), Seg("Ebb"), Night.Program, Night).Reason.Should().Be("Needs slack water, current under 1 kn");

    [Test]
    public void Fit_refuses_wind_at_the_limit_and_names_the_front()
    {
        var deckJob = Voyage.Job("net12") with { Id = "test", Needs = new Needs(Slack: false, Wind: 20) };
        Voyage.Evaluate(deckJob, Seg("Flood", 1), Night.Program, Night).Reason.Should().Be("Wind 22 kn, limit 20");
        Voyage.Evaluate(deckJob, Seg("Front · NW 25–30 kn"), Night.Program, Night).Reason.Should().Be("NW front, 25–30 kn on deck");
    }

    [Test]
    public void Fit_refuses_a_release_before_sunrise()
        => Voyage.Evaluate(Voyage.Job("m3"), Seg("LW slack"), Night.Program, Night).Reason
            .Should().Be($"Needs daylight, sunrise {Night.Sunrise:HH:mm}");

    [Test]
    public void Fit_counts_the_steaming_from_the_last_station()
    {
        var plan = Night.Program.Add(Placed("ctd12", Dec(1, 35)));
        Voyage.Evaluate(Voyage.Job("ctd13"), Seg("LW slack"), plan, Night).Reason.Should().Be("Steaming from P-12 takes 60 min");
    }

    [Test]
    public void Fit_waits_for_the_ship_to_reach_the_station()
    {
        var early = NightAt(N0);
        Voyage.Evaluate(Voyage.Job("ctd13"), early.Segments[1], early.Program, early).Reason.Should().Be("The ship isn’t on station yet");
    }

    [Test]
    public void Fit_bumps_past_busy_deck_work_in_five_minute_steps()
    {
        var busy = new Activity("busy", "Busy", "Busy", "P-13", Lane.Deck, Dec(7, 50), 40);
        var fit = Voyage.Evaluate(Voyage.Job("ctd13"), Seg("HW slack", 1), Night.Program.Add(busy), Night);
        fit.Fits.Should().BeTrue();
        fit.Start.Should().Be(Dec(8, 30));
    }

    [Test]
    public void Fit_refuses_a_window_with_no_room_left()
    {
        var busy = new Activity("busy", "Busy", "Busy", "P-13", Lane.Deck, Dec(7, 50), 45);
        Voyage.Evaluate(Voyage.Job("ctd13"), Seg("HW slack", 1), Night.Program.Add(busy), Night).Reason.Should().Be("No room left in this window");
    }

    [Test]
    public void Fit_warns_when_a_cast_crosses_the_science_watch_change()
    {
        var fit = Voyage.Evaluate(Voyage.Job("ctd12"), Seg("LW slack"), Night.Program, Night);
        fit.Fits.Should().BeTrue();
        fit.Start.Should().Be(Dec(1, 35));
        fit.Warning.Should().Be("The science watch changes at 02:00, in the middle of this cast. Science 2 should be on deck by 01:50.");
    }

    [Test]
    public void Place_all_lands_the_queue_where_the_morning_finds_it()
    {
        var placed = Voyage.PlaceAll(Voyage.Jobs.Select(j => j.Id), Night.Program, Night);
        placed.Select(p => (p.JobId, p.Start.ToString("HH:mm"))).Should().Equal(
            ("ctd12", "01:35"),
            ("net12", "22:30"),
            ("ctd13", "07:50"),
            ("m3", "09:00"));
    }

    [Test]
    public void Options_skip_windows_behind_now()
    {
        var options = Voyage.Options(Voyage.Job("ctd12"), Night.Program, Night);
        options.Should().HaveCount(7, "the evening flood and slack end before 21:50");
        options[0].Segment.Label.Should().Be("Ebb");
        options.Count(o => o.Fit.Fits).Should().Be(2);
    }

    // ------------------------------------------------------------ the voyage around now

    [Test]
    public void Last_night_is_placed_and_tonight_waits_for_the_user()
    {
        var morning = Dec(8, 10);
        var state = Voyage.Build(morning, Extremes, []);
        state.Night.Start.Should().Be(Dec(18, 0));
        state.Queue.Should().Equal("ctd12", "net12", "ctd13", "m3");
        var cast = state.Activities.Single(a => a.Id == "ctd13@1130");
        cast.Start.Should().Be(Dec(7, 50));
        cast.StateAt(morning).Should().Be(ActivityState.Now);
        state.NextDeck!.JobId.Should().Be("m3");
        state.Activities.Should().Contain(a => a.Title == "Steam to M-3 · 4.8 nm" && a.Start == Dec(8, 40));
    }

    [Test]
    public void The_ship_moves_along_each_transit()
    {
        var state = Voyage.Build(Now, Extremes, []);
        Voyage.ShipNm(state.Activities, Nov(21, 0)).Should().BeApproximately(43.1, 0.01);
        Voyage.ShipNm(state.Activities, Nov(22, 5)).Should().BeApproximately(45.55, 0.01);
        Voyage.ShipNm(state.Activities, Nov(23, 0)).Should().BeApproximately(48.0, 0.01);
        Voyage.StationAt(48.0).Should().Be("P-12");
    }

    // ------------------------------------------------------------ the bridge copy

    [Test]
    public void Plan_book_sends_and_undoes_in_batches()
    {
        var a = new Placement("net12", N0, Nov(22, 30));
        var b = new Placement("ctd12", N0, Dec(1, 35));
        var book = PlanBook.Empty;
        book.CanSend.Should().BeFalse();
        book.SendLabel.Should().Be("Send plan to bridge");

        book = book.Place([a]).Place([b]);
        book.CanSend.Should().BeTrue();
        book.Undo().Should().Match<PlanBook>(x => x.Dirty && x.Placements.Count == 1);
        book.Undo().Undo().Dirty.Should().BeFalse();

        book = book.BeginSend();
        book.SendLabel.Should().Be("Sending to the bridge…");
        book.CanSend.Should().BeFalse();
        book = book.Sent();
        book.SendLabel.Should().Be("Sent · v5");
        book.CanUndo.Should().BeFalse();
        book.Place([new Placement("m3", N0, Dec(9, 0))]).SendLabel.Should().Be("Send plan to bridge");
    }
}
