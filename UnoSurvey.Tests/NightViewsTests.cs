namespace UnoSurvey.Tests;

/// <summary>
/// The night plan page's view rules on the prototype's night: Monday 30 November 2026 from 18:00, now 21:40, with the
/// tides <see cref="VoyageTests"/> uses.
/// </summary>
public class NightViewsTests
{
    private static readonly TimeSpan Est = TimeSpan.FromHours(-5);
    private static DateTimeOffset Nov(int hour, int minute) => new(2026, 11, 30, hour, minute, 0, Est);
    private static DateTimeOffset Dec(int hour, int minute) => new(2026, 12, 1, hour, minute, 0, Est);

    private static readonly DateTimeOffset Now = Nov(21, 40);

    private static readonly IImmutableList<TideExtreme> Extremes = ImmutableList.Create(
        new TideExtreme(Nov(13, 57), 0.66, TideKind.Low),
        new TideExtreme(Nov(20, 10), 3.95, TideKind.High),
        new TideExtreme(Dec(2, 20), 0.65, TideKind.Low),
        new TideExtreme(Dec(8, 35), 3.95, TideKind.High),
        new TideExtreme(Dec(14, 47), 0.65, TideKind.Low));

    private static VoyageState State(params Placement[] placed) => Voyage.Build(Now, Extremes, placed);

    private static TideSeries Tides(IImmutableList<TidePoint>? observed = null)
    {
        var (from, to) = TideService.Span(Now);
        var model = HarmonicTide.Build(Now, from, to) with { Extremes = Extremes };
        return observed is null ? model : model with { Observed = observed };
    }

    private static NightView Build(VoyageState v, PlanBook? book = null, string selected = "", string choice = "")
        => NightViews.Build(v, Tides(), book ?? PlanBook.Empty, selected, choice);

    // ------------------------------------------------------------ header and queue

    [Test]
    public void Queue_lists_the_four_waiting_stations()
    {
        var view = Build(State());

        view.Queue.Select(c => c.JobId).Should().Equal("ctd12", "net12", "ctd13", "m3");
        view.QueueCount.Should().Be("4 waiting");
        view.Subtitle.Should().StartWith("4 stations still need a working window.");
        view.CanPlaceAll.Should().BeTrue();
        view.CanSend.Should().BeFalse("nothing changed since the bridge got version 4");
    }

    [Test]
    public void When_line_names_the_day_the_ship_and_the_front()
    {
        var view = Build(State());

        view.When.Should().StartWith("Monday 30 November, 21:40 · ");
        view.When.Should().MatchRegex(@" · [A-Z]+ front (due|until) \d\d:\d\d$");
    }

    [Test]
    public void Foot_counts_the_stations_that_fit_before_the_front()
    {
        var v = State();
        var view = Build(v);
        var before = v.Queue.Select(Voyage.Job)
            .Count(j => Voyage.FirstFit(j, v.NightPlan, v.Night) is { } f && f.Fit.Start < v.Night.Front.Start);

        view.QueueFoot.Should().MatchRegex($"front (arrives )?at {v.Night.Front.Start:HH:mm}");
        if (before is > 0 and < 4)
        {
            view.QueueFoot.Should().StartWith($"{before} of 4 fit before");
        }
    }

    [Test]
    public void Placing_a_station_takes_it_off_the_queue_and_arms_send()
    {
        var v0 = State();
        var job = Voyage.Job("net12");
        var fit = Voyage.FirstFit(job, v0.NightPlan, v0.Night)!;
        var placement = new Placement(job.Id, v0.Night.Start, fit.Fit.Start);
        var book = PlanBook.Empty.Place([placement]);

        var view = Build(State(placement), book);

        view.Queue.Select(c => c.JobId).Should().NotContain("net12");
        view.QueueCount.Should().Be("3 waiting");
        view.CanSend.Should().BeTrue();
        view.SendLabel.Should().Be("Send plan to bridge");
    }

    [Test]
    public void Opening_a_card_fills_the_inspector_with_its_windows()
    {
        var v = State();
        var first = NightViews.FirstChoice(Voyage.Job("ctd12"), v.NightPlan, v.Night);

        var view = Build(v, selected: "ctd12", choice: first);

        view.Inspector.IsOpen.Should().BeTrue();
        view.Inspector.Title.Should().Be("CTD and rosette");
        view.Inspector.Needs.Select(n => n.Text).Should().Equal("Slack water, current under 1 kn", "Wind under 25 kn on deck");
        view.Inspector.Options.Should().ContainSingle(o => o.IsChosen).Which.SegmentId.Should().Be(first);
        view.Inspector.CanPlace.Should().BeTrue();
        view.Queue.Single(c => c.JobId == "ctd12").IsSelected.Should().BeTrue();
    }

    [Test]
    public void Inspector_stays_closed_without_a_selection()
        => Build(State()).Inspector.IsOpen.Should().BeFalse();

    // ------------------------------------------------------------ timeline

    [Test]
    public void Scene_splits_the_water_at_now()
    {
        var v = State();
        var scene = NightViews.Scene(v, Tides());
        var nowF = v.Night.Fraction(Now);

        scene.HasNow.Should().BeTrue();
        scene.NowText.Should().Be("Now 21:40");
        scene.Past.Should().OnlyContain(s => s.F <= nowF + 1e-9);
        scene.Future.Should().OnlyContain(s => s.F >= v.Night.Fraction(Now.AddMinutes(-6)) - 1e-9);
        scene.Past.First().F.Should().Be(0);
        scene.Future.Last().F.Should().BeApproximately(1, 1e-9);
    }

    [Test]
    public void Ticks_every_two_hours_name_the_day_at_midnight()
    {
        var scene = NightViews.Scene(State(), Tides());

        scene.Ticks.Select(t => t.Label).Should().Equal("18", "20", "22", "Tue", "02", "04", "06", "08", "10", "12");
        scene.Ticks.Single(t => t.Day).Label.Should().Be("Tue");
    }

    [Test]
    public void Past_water_falls_back_to_the_prediction_where_the_gauge_lags()
    {
        var v = State();
        var lagging = ImmutableList.Create(new TidePoint(Nov(17, 0), 9.0), new TidePoint(Nov(19, 0), 9.0));
        var scene = NightViews.Scene(v, Tides(lagging));
        var predicted = Tides().Predicted;

        scene.Past.Where(s => s.F <= v.Night.Fraction(Nov(19, 0))).Should().OnlyContain(s => s.Level == 9.0);
        // Samples run every 6 minutes from 18:00, so the last one before 21:40 is 21:36.
        scene.Past.Last().Level.Should().BeApproximately(Voyage.LevelAt(predicted, Nov(21, 36)), 1e-9);
    }

    // ------------------------------------------------------------ cursor and jumps

    [Test]
    public void Cursor_follows_now_and_stays_inside_the_night()
    {
        var night = State().Night;

        NightViews.CursorTime(night, TimeCursor.FollowNow).Should().Be(Now);
        NightViews.CursorTime(night, new TimeCursor(night.Start.AddHours(-3))).Should().Be(night.Start);
        NightViews.CursorTime(night, new TimeCursor(night.End.AddHours(3))).Should().Be(night.End);
    }

    [Test]
    public void Jumps_land_on_now_slack_front_and_sunrise()
    {
        var night = State().Night;

        NightViews.Jump(night, "Now").Should().BeNull();
        NightViews.Jump(night, "Sunrise").Should().Be(night.Sunrise);
        NightViews.Jump(night, "Front").Should().Be(night.Front.Start.AddHours(1));
        var slack = NightViews.Jump(night, "LW slack")!.Value;
        night.Segments.Should().Contain(s => s.Label == "LW slack" && s.Start <= slack && slack <= s.End);
    }

    [Test]
    public void Cursor_view_reads_conditions_at_the_cursor()
    {
        var v = State();
        var at = NightViews.At(v, Tides(), new TimeCursor(Nov(23, 0)));

        at.Clock.Should().Be("23:00");
        at.Minutes.Should().Be(300);
        at.Fraction.Should().BeApproximately(v.Night.Fraction(Nov(23, 0)), 1e-9);
        at.ShipLeft.Should().BeInRange(0, 1);
        at.Light.Should().Be("Dark");
    }

    // ------------------------------------------------------------ along the line

    [Test]
    public void Stations_sit_along_the_line_by_distance()
    {
        var marks = Build(State()).Stations;

        marks.Select(m => m.Name).Should().Equal("P-07", "P-08", "P-09", "P-10", "P-11", "P-12", "P-13", "M-3");
        marks.Should().OnlyContain(m => m.Left >= 0 && m.Left <= 1);
        marks.Select(m => m.Left).Should().BeInAscendingOrder();
        marks.Single(m => m.Name == "P-13").State.Should().Be(StationState.Queued);
        marks.Single(m => m.Name == "P-13").Aria.Should().Be("P-13, waiting for a window");
    }

    [Test]
    public void Picking_a_station_opens_its_queued_job_or_says_why_not()
    {
        var v = State();

        NightViews.PickStation(v, "P-13").JobId.Should().Be("ctd13");
        NightViews.PickStation(v, "P-08").Should().Be(((string?)null, "P-08 was sampled earlier on this leg"));
    }
}
