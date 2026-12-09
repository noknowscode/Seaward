namespace UnoSurvey.Tests;

public class BoardsTests
{
    private static readonly DayPlan Plan = PlanBuilder.Build(Fixtures.Anchor, Fixtures.Extremes);
    private static readonly ImmutableHashSet<string> None = ImmutableHashSet<string>.Empty;

    [Test]
    public void Groups_today_tonight_tomorrow_with_counts()
    {
        var board = Boards.Plan(Plan, [], None, None, SavedView.None, "");
        board.Groups.Select(g => (g.Title, g.DateText, g.CountText)).Should().Equal(
            ("TODAY", "MON 30 NOV", "3 to do"),
            ("TONIGHT", "MON 30 NOV", "1 to do"),
            ("TOMORROW", "TUE 1 DEC", "1 to do"));
        board.Summary.Should().Be("5 to do · each fits a window");
        board.Next!.Id.Should().Be("1.1");
        board.Groups[0].Rows[0].IsNext.Should().BeTrue();
    }

    [Test]
    public void Done_moves_next_and_counts_down()
    {
        var board = Boards.Plan(Plan, [], None.Add("1.1"), None, SavedView.None, "");
        board.ToDo.Should().Be(4);
        board.Next!.Id.Should().Be("1.2");
        board.Groups[0].Rows[0].IsDone.Should().BeTrue();
        board.Groups[0].Rows[1].IsNext.Should().BeTrue();
    }

    [Test]
    public void Saved_view_and_search_filter_the_plan()
    {
        var slack = Boards.Plan(Plan, [], None, None, SavedView.SlackOnly, "");
        slack.Groups.SelectMany(g => g.Rows).Select(r => r.Id).Should().Equal("1.2", "3.1");
        slack.FilterLabel.Should().Be("Slack water only");

        var search = Boards.Plan(Plan, [], None, None, SavedView.None, "mooring");
        search.Groups.SelectMany(g => g.Rows).Select(r => r.Id).Should().Equal("3.1");
        search.Summary.Should().Be("1 of 5 shown · 5 to do");

        var nothing = Boards.Plan(Plan, [], None, None, SavedView.None, "zzz");
        nothing.IsEmpty.Should().BeTrue();
    }

    [Test]
    public void Collapse_and_collapse_all_label()
    {
        var some = Boards.Plan(Plan, [], None, None.Add("0"), SavedView.None, "");
        some.Groups[0].IsCollapsed.Should().BeTrue();
        some.ToggleAllLabel.Should().Be("Collapse all");

        var all = Boards.Plan(Plan, [], None, None.Add("0").Add("1").Add("2"), SavedView.None, "");
        all.ToggleAllLabel.Should().Be("Expand all");
    }

    [Test]
    public void Next_stop_reads_like_the_binnacle()
    {
        var line = SurveyService.Build(Fixtures.Anchor);
        var next = Boards.Next(Plan.Events[0], Fixtures.Anchor, line);
        next.Station.Should().Be("P-12");
        next.Countdown.Should().Be("in 1 h 15 m");
        next.Brief.Should().Be("CTD to 105 m · 4.9 nm · ETA 13:30");
    }

    [Test]
    public void Line_board_names_the_next_cast_and_carries_the_track()
    {
        var line = SurveyService.Build(Fixtures.Anchor);
        var board = Boards.Line(line, Plan.Events[0], echo: false, Fixtures.Anchor.AddHours(-28));
        board.Meta.Should().Be("70% run · 5 casts done, 2 planned");
        board.ProgressText.Should().Be("P-11 done · ship at 43.1 nm");
        board.NextText.Should().Be("Next P-12 · 13:30");
        board.Casts.Select(c => c.Id).Should().Equal("P-11", "P-10", "P-09", "P-08", "P-07");
        board.Casts.Single(c => c.Id == "P-08").StatusText.Should().Be("Suspect at 112 m");
        board.IsTemp.Should().BeTrue();
        board.Mode.Should().Be(0);

        var echo = Boards.Line(line, null, echo: true, Fixtures.Anchor);
        echo.IsEcho.Should().BeTrue();
        echo.Mode.Should().Be(1);
        echo.NextText.Should().Be("Next P-12");
    }
}
