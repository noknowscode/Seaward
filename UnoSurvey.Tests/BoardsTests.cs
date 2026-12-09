namespace UnoSurvey.Tests;

public class BoardsTests
{
    private static readonly DayPlan Plan = PlanBuilder.Build(Fixtures.Anchor, Fixtures.Extremes);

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
