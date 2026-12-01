namespace UnoSurvey.Tests;

public class WindowBuilderTests
{
    private static readonly WeatherFront Front = Forecast.FrontFor(Fixtures.Anchor);

    [Test]
    public void Slack_is_thirty_minutes_either_side_of_each_extreme()
    {
        var windows = WindowBuilder.Build(Fixtures.Extremes, Front, Fixtures.Anchor.AddHours(-2), Fixtures.Anchor.AddHours(24));
        var hw = windows.Single(w => w.Kind == WindowKind.HighSlack && w.Peak == Fixtures.At(30, 14, 54));
        hw.Start.Should().Be(Fixtures.At(30, 14, 24));
        hw.End.Should().Be(Fixtures.At(30, 15, 24));
    }

    [Test]
    public void Weather_band_and_run_before_it()
    {
        var windows = WindowBuilder.Build(Fixtures.Extremes, Front, Fixtures.Anchor.AddHours(-2), Fixtures.Anchor.AddHours(24));
        windows.Should().ContainSingle(w => w.Kind == WindowKind.WeatherLimited && w.Start == Front.Start && w.End == Front.End);
        windows.Should().ContainSingle(w => w.Kind == WindowKind.BeforeFront && w.End == Front.Start);
        windows.Should().BeInAscendingOrder(w => w.Start);
    }

    [Test]
    public void Slack_inside_the_weather_band_is_not_usable()
    {
        var inBand = new WorkWindow(WindowKind.HighSlack, Front.Start.AddHours(5), Front.Start.AddHours(6), Front.Start.AddHours(5.5));
        var after = new WorkWindow(WindowKind.LowSlack, Front.End.AddHours(3), Front.End.AddHours(4), Front.End.AddHours(3.5));
        WindowBuilder.IsUsableSlack(inBand, Front).Should().BeFalse();
        WindowBuilder.IsUsableSlack(after, Front).Should().BeTrue();
    }

    [Test]
    public void Window_list_leads_with_the_open_run_and_skips_slack_in_the_band()
    {
        var now = Fixtures.Anchor;
        var plan = PlanBuilder.Build(now, Fixtures.Extremes);
        var chart = Boards.Chart(Fixtures.Series(now), plan, [], ImmutableHashSet<string>.Empty, now);
        var rows = Boards.Windows(chart).Rows;

        rows[0].StartText.Should().Be("Now");
        rows[0].IsOpen.Should().BeTrue();
        rows[0].Detail.Should().Be("Events 1.1 · 1.3 · 2.1");
        rows.Should().Contain(r => r.Title == "High-water slack" && r.StartText == "14:24" && r.Detail == "1.2 plankton net" && r.Status == "in 2 h 09 m");
        rows.Should().Contain(r => r.Kind == WindowKind.WeatherLimited && r.StartText == "21:00" && r.EndText == "06:00");
        rows.Should().NotContain(r => r.StartText == "02:48", "the 03:18 high is inside the weather-limited band");
        rows.Should().Contain(r => r.Title == "Low-water slack" && r.StartText == "08:57" && r.Detail == "Tue · 3.1 recover mooring M-3");
    }
}
