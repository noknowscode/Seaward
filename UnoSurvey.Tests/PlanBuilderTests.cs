namespace UnoSurvey.Tests;

public class PlanBuilderTests
{
    private static DayPlan Plan() => PlanBuilder.Build(Fixtures.Anchor, Fixtures.Extremes);

    [Test]
    public void Front_arrives_nine_hours_into_the_session()
    {
        var front = Forecast.FrontFor(Fixtures.Anchor);
        front.Start.Should().Be(Fixtures.At(30, 21, 0));
        front.End.Should().Be(new DateTimeOffset(2026, 12, 1, 6, 0, 0, Fixtures.Est));
    }

    [Test]
    public void Builds_the_prototype_day_from_the_tide()
    {
        var events = Plan().Events;
        events.Select(e => (e.Id, e.Time.ToString("HH:mm"), e.Title, e.Window)).Should().Equal(
            ("1.1", "13:30", "CTD and rosette", WindowKind.BeforeFront),
            ("1.2", "15:05", "Plankton net", WindowKind.HighSlack),
            ("1.3", "17:00", "Run SL-04 to P-13", WindowKind.BeforeFront),
            ("2.1", "20:30", "Secure deck, heave to", WindowKind.BeforeFront),
            ("3.1", "09:15", "Recover mooring M-3", WindowKind.LowSlack));
    }

    [Test]
    public void Slack_jobs_fall_inside_their_slack_window()
    {
        var plan = Plan();
        var windows = WindowBuilder.Build(Fixtures.Extremes, plan.Front, Fixtures.Anchor.AddHours(-2), Fixtures.Anchor.AddHours(24));
        foreach (var e in plan.Events.Where(e => e.Window is WindowKind.HighSlack or WindowKind.LowSlack))
        {
            windows.Should().Contain(w => w.Kind == e.Window && w.Contains(e.Time), $"{e.Id} is planned at slack");
        }
    }

    [Test]
    public void Night_jobs_group_with_the_evening_they_start_on()
    {
        var anchor = Fixtures.At(30, 19, 12);
        PlanBuilder.GroupKey(Fixtures.At(30, 20, 30), anchor).Should().Be(1);
        PlanBuilder.GroupKey(new DateTimeOffset(2026, 12, 1, 1, 45, 0, Fixtures.Est), anchor).Should().Be(1);
        PlanBuilder.GroupKey(new DateTimeOffset(2026, 12, 1, 13, 30, 0, Fixtures.Est), anchor).Should().Be(2);
        PlanBuilder.GroupTitle(1).Should().Be("TONIGHT");
    }

    [Test]
    public void New_jobs_go_into_the_next_usable_window()
    {
        var plan = Plan();
        var windows = WindowBuilder.Build(Fixtures.Extremes, plan.Front, Fixtures.Anchor.AddHours(-2), Fixtures.Anchor.AddHours(24));

        var (time, kind) = PlanBuilder.NextSlot(Fixtures.Anchor, windows, plan.Front);
        kind.Should().Be(WindowKind.BeforeFront);
        time.Should().Be(Fixtures.At(30, 12, 30));

        var (late, lateKind) = PlanBuilder.NextSlot(Fixtures.At(30, 20, 50), windows, plan.Front);
        lateKind.Should().Be(WindowKind.LowSlack, "the deck is weather-limited until 06:00, so the next slack after it is used");
        late.Should().Be(new DateTimeOffset(2026, 12, 1, 9, 0, 0, Fixtures.Est));
    }
}
