namespace UnoSurvey.Tests;

/// <summary>
/// Today's view rules on the prototype's morning: Tuesday 1 December 2026 at 08:10, the P-13 cast on deck and M-3 next,
/// with the tides <see cref="NightViewsTests"/> uses carried on through Wednesday.
/// </summary>
public class TodayViewsTests
{
    private static readonly TimeSpan Est = TimeSpan.FromHours(-5);
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("EST", Est, "EST", "EST");
    private static DateTimeOffset At(int day, int hour, int minute) => new(2026, day == 30 ? 11 : 12, day, hour, minute, 0, Est);

    private static readonly DateTimeOffset Now = At(1, 8, 10);

    private static readonly IImmutableList<TideExtreme> Extremes = ImmutableList.Create(
        new TideExtreme(At(30, 13, 57), 0.66, TideKind.Low),
        new TideExtreme(At(30, 20, 10), 3.95, TideKind.High),
        new TideExtreme(At(1, 2, 20), 0.65, TideKind.Low),
        new TideExtreme(At(1, 8, 35), 3.95, TideKind.High),
        new TideExtreme(At(1, 14, 47), 0.65, TideKind.Low),
        new TideExtreme(At(1, 21, 0), 3.95, TideKind.High),
        new TideExtreme(At(2, 3, 13), 0.65, TideKind.Low),
        new TideExtreme(At(2, 9, 25), 3.95, TideKind.High));

    private static VoyageState State(DateTimeOffset? now = null) => Voyage.Build(now ?? Now, Extremes, []);

    private static TideSeries Tides(DateTimeOffset? now = null)
    {
        var t = now ?? Now;
        return HarmonicTide.Build(t, t.AddHours(-30), t.AddHours(30)) with { Extremes = Extremes };
    }

    private static TodayView Build(DateTimeOffset? now = null, bool echo = false)
        => TodayViews.Build(State(now), Tides(now), SurveyService.Build(Now), Now, Zone, echo);

    private static TodayPlan Plan(ImmutableHashSet<string>? flipped = null, ImmutableHashSet<string>? toggled = null, string query = "", IReadOnlyList<PlanEvent>? logged = null)
        => TodayViews.Plan(State(), Extremes, flipped ?? [], logged ?? [], toggled ?? [], query);

    // ------------------------------------------------------------ top

    [Test]
    public void Top_names_the_day_the_place_and_both_clocks()
    {
        var top = Build().Top;

        top.Title.Should().Be("Tuesday 1 December");
        top.Meta.Should().MatchRegex(@"^Leg 2, day 4 of 9 · Line SL-04, station P-13 · 48°\d\d\.\d′N 6\d°\d\d\.\d′W$");
        top.Clock.Should().Be("08:10");
        top.ClockSub.Should().Be("ship time EST · 13:10 UTC");
    }

    [Test]
    public void Position_runs_along_the_line_and_rolls_minutes_into_degrees()
    {
        TodayViews.Position(0).Should().Be("48°27.0′N 69°20.0′W");
        TodayViews.Position(61.9).Should().Be("48°45.0′N 67°50.5′W");
    }

    // ------------------------------------------------------------ now

    [Test]
    public void Now_shows_the_P13_cast_on_its_way_down()
    {
        var now = Build().Now;

        now.Title.Should().Be("CTD cast at P-13");
        now.Tag.Should().Be("Casting");
        now.IsCast.Should().BeTrue();
        now.Figures.Select(f => $"{f.Name}={f.Value} {f.Unit}".Trim()).Should().Equal(
            "Depth=100 of 120 m", "Descending=0.1 m/s", $"Temperature={now.Figures[2].Value} °C", "Bottles fired=0 of 2", "Started=07:50", "On deck=≈ 08:40");
        now.Note.Should().Be("Bottles fire at 120 m and at 5 m on the way up. Science watch 2 is on deck.");
        now.Trace!.MaxDepth.Should().Be(120);
        now.Trace.Reached.Should().BeApproximately(100, 0.5);
    }

    [Test]
    public void Cast_deploys_descends_holds_hauls_and_recovers_in_its_slot()
    {
        var cast = State().Activities.First(a => a.JobId == "ctd13");

        TodayViews.CastAt(cast, At(1, 7, 52)).Tag.Should().Be("Deploying");
        // 50 min, 2 bottles: 36 min of travel, 18 down; the bottom bottle holds from 08:13 to 08:15.
        var bottom = TodayViews.CastAt(cast, At(1, 8, 14));
        bottom.Tag.Should().Be("At bottom");
        bottom.Fired.Should().Be(1);
        bottom.Depth.Should().Be(120);
        var up = TodayViews.CastAt(cast, At(1, 8, 20));
        up.Tag.Should().Be("Hauling");
        up.Depth.Should().BeLessThan(120);
        TodayViews.CastAt(cast, At(1, 8, 38)).Should().Match<CastPhase>(p => p.Tag == "Recovering" && p.Fired == 2 && p.Depth == 0);
    }

    [Test]
    public void Now_reads_nothing_on_deck_between_jobs()
    {
        var now = Build(At(1, 7, 40)).Now;

        now.HasJob.Should().BeFalse();
        now.Title.Should().Be("Nothing on deck");
        now.Note.Should().Be("On station P-13. CTD cast at P-13 starts at 07:50.");
        now.Trace.Should().BeNull();
    }

    // ------------------------------------------------------------ next

    [Test]
    public void Next_is_the_M3_recovery_with_every_check_met()
    {
        var next = Build().Next;

        next.Title.Should().Be("Recover mooring M-3");
        next.Time.Should().Be("09:00");
        next.Countdown.Should().Be("in 50 min · 2 h on deck");
        next.Checks.Select(c => c.Name).Should().Equal("Slack water", "Wind", "Daylight", "On station");
        next.Checks.Should().OnlyContain(c => c.Ok);
        next.Checks[0].Value.Should().Be("Until 09:20, release fires by 09:10");
        next.Checks[1].Value.Should().EndWith("Limit 20 kn");
        next.Checks[3].Value.Should().Be("20 min from P-13, 4.8 nm");
        next.SignalLead.Should().Be("Up at 09:00,");
        next.SignalText.Should().Be("ball, diamond, ball until about 11:00.");
    }

    [Test]
    public void Next_flags_a_check_the_job_does_not_meet()
    {
        var v = State();
        var m3 = v.Activities.First(a => a.JobId == "m3");
        var segments = TodayViews.DaySegments(Now, Extremes);

        // The same job an hour after the slack ends: the slack check fails, the others hold.
        var late = TodayViews.Checks(m3 with { Start = At(1, 10, 30) }, v, Extremes, segments);

        late.First(c => c.Name == "Slack water").Ok.Should().BeFalse();
        late.First(c => c.Name == "Slack water").Value.Should().MatchRegex(@"^Current \d\.\d kn at 10:30$");
    }

    // ------------------------------------------------------------ at the ship

    [Test]
    public void Ship_reads_the_wind_the_current_and_the_sun()
    {
        var ship = Build().Ship;

        ship.Wind.Value.Should().Be("NW 15 kn");
        ship.Wind.Sub.Should().StartWith("gusts 20, ");
        ship.Current.Sub.Should().Be("flood, slack 08:35");
        ship.Sea.Value.Should().Be("1.3 m");
        ship.Sun.Value.Should().StartWith("rose ");
    }

    // ------------------------------------------------------------ water

    [Test]
    public void Scene_spans_06_to_06_with_the_day_name_at_midnight()
    {
        var scene = Build().Scene;

        scene.Ticks.Select(t => t.Label).Should().Equal("06", "09", "12", "15", "18", "21", "Wed", "03", "06");
        scene.NowLeft.Should().BeApproximately(130 / 1440.0, 1e-6);
        scene.Bands.Should().Contain(b => b.Tag == "HW slack");
        scene.Bands.Where(b => b.Kind == SegmentKind.Front).Should().HaveCount(2, "the front at each end of the span");
    }

    [Test]
    public void Scene_marks_the_cast_now_and_rings_the_next_job()
    {
        var chips = Build().Scene.Chips.Where(c => c.Lane == Lane.Deck).ToList();

        chips.Single(c => c.LongLabel == "P-13 CTD").Tone.Should().Be(ChipTone.Now);
        chips.Single(c => c.LongLabel == "M-3 recovery").Tone.Should().Be(ChipTone.Planned);
        chips.Where(c => c.LongLabel is not "P-13 CTD" and not "M-3 recovery").Should().OnlyContain(c => c.Tone == ChipTone.Plain);
    }

    [Test]
    public void Scene_labels_the_extremes_and_moves_a_near_one_beside_now()
    {
        var extremes = Build().Scene.Extremes;

        extremes.Select(e => e.Text).Should().Equal("HW 08:35", "LW 14:47", "HW 21:00", "LW 03:13");
        extremes[0].After.Should().BeTrue("high water is 25 min away");
        extremes.Skip(1).Should().OnlyContain(e => !e.After);
    }

    // ------------------------------------------------------------ plan

    [Test]
    public void Plan_groups_the_day_and_folds_the_finished_night()
    {
        var plan = Plan();

        plan.Title.Should().Be("Plan for Tuesday");
        plan.Groups.Select(g => g.Name).Should().Equal("Overnight", "Morning", "Afternoon", "Tonight");
        plan.Groups[0].Should().Match<TodayGroup>(g => g.Count == "7 done" && !g.IsOpen);
        plan.Groups[1].Rows.Select(r => r.Time).Should().Equal("07:50", "08:40", "09:00", "11:15");
        plan.Groups[1].Rows[0].IsNow.Should().BeTrue();
        plan.Groups[1].Rows[2].Window.Should().Be("HW slack", "slack is what the release waits for");
        plan.Summary.Should().Be("13 to do · each fits a window");
    }

    [Test]
    public void Marking_a_row_flips_it_against_the_clock()
    {
        var m3 = State().Activities.First(a => a.JobId == "m3").Id;
        var overnightCast = State().Activities.First(a => a.JobId == "ctd12").Id;

        var plan = Plan(flipped: [m3, overnightCast]);

        plan.Groups[1].Rows.Single(r => r.Id == m3).Should().Match<TodayRow>(r => r.IsDone && r.Label.StartsWith("Mark not done"));
        plan.Groups[0].Count.Should().Be("1 to do", "the P-12 cast is marked back to do");
        plan.Groups[0].IsOpen.Should().BeTrue("a group with work left opens");
    }

    [Test]
    public void Toggling_a_group_opens_or_folds_it_against_its_default()
    {
        Plan(toggled: ["overnight"]).Groups[0].IsOpen.Should().BeTrue();
        Plan(toggled: ["morning"]).Groups[1].IsOpen.Should().BeFalse();
    }

    [Test]
    public void Search_keeps_matching_rows_and_says_when_nothing_matches()
    {
        var plan = Plan(query: "p-09");

        plan.Groups.SelectMany(g => g.Rows).Select(r => r.Title).Should().Equal(
            "Steam to P-09 · 26.8 nm", "CTD and rosette at P-09", "Secchi disk and phytoplankton at P-09");
        plan.Groups.Should().OnlyContain(g => g.IsOpen);

        var none = Plan(query: "kraken");
        none.IsEmpty.Should().BeTrue();
        none.EmptyText.Should().Be("Nothing on today’s plan matches “kraken”.");
    }

    [Test]
    public void Logged_entries_join_the_list_as_done()
    {
        // Stamped with the clock's seconds, a moment after the minute the views run on.
        var log = new PlanEvent("L1", Now.AddSeconds(37), "Position logged", "53.0 nm on SL-04", "P-13", WindowKind.BeforeFront, Logged: true);

        var row = Plan(logged: [log]).Groups[1].Rows.Single(r => r.Id == "L1");

        row.Should().Match<TodayRow>(r => r.IsDone && r.Window == "Logged" && r.Time == "08:10");
    }

    // ------------------------------------------------------------ along

    [Test]
    public void Along_shows_the_temperature_section_with_its_stations()
    {
        var along = Build().Along;

        along.IsEcho.Should().BeFalse();
        along.Echo.Should().BeNull();
        along.Meta.Should().MatchRegex(@"^\d of 7 cast · \d waiting for QC$");
        along.Stations.Should().HaveCount(8);
        along.Stations[0].Left.Should().BeApproximately((18.2 - 15) / 45, 1e-9);
        (along.X0, along.X3, along.Y3).Should().Be(("15 nm", "60 nm", "300"));
    }

    [Test]
    public void Echogram_covers_the_last_six_hours_under_the_ship()
    {
        var along = Build(echo: true).Along;

        along.IsEcho.Should().BeTrue();
        (along.X0, along.X1, along.X3).Should().Be(("02:10", "04:10", "08:10"));
        along.Echo!.Bed.Should().HaveCount(TodayViews.EchoColumns);
        along.Echo.Range.Should().BeGreaterThan(along.Echo.Bed.Max());
        (along.Echo.Range % 50).Should().Be(0);
        along.Note.Should().Be("Scattering layer sank after sunrise");
        along.Echo.Layer[^1].Should().BeGreaterThan(along.Echo.Layer[0], "the layer sinks once the sun is up");
    }

    [Test]
    public void Backscatter_is_loudest_at_the_bed()
    {
        TodayViews.Sv(0, 120, bed: 120, layer: 40).Should().BeGreaterThan(TodayViews.Sv(0, 80, bed: 120, layer: 40));
        TodayViews.Sv(0, 40, bed: 120, layer: 40).Should().BeGreaterThan(TodayViews.Sv(0, 90, bed: 120, layer: 40) - 4);
    }
}
