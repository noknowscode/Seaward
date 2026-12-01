using System.Text.Json;

namespace UnoSurvey.Tests;

public class TideTests
{
    [Test]
    public void Harmonic_model_alternates_highs_and_lows_about_six_hours_apart()
    {
        var now = Fixtures.Anchor;
        var (from, to) = TideService.Span(now);
        var series = HarmonicTide.Build(now, from, to);

        series.Source.Should().Be(TideSource.Model);
        // The chart spans 24 h; extremes reach 7 h either side of it (38 h, about six highs and lows).
        series.Extremes.Count.Should().BeInRange(5, 8);
        series.Extremes.Should().Contain(e => e.Time > to, "jobs after the front need a slack past the chart edge");
        for (var i = 1; i < series.Extremes.Count; i++)
        {
            series.Extremes[i].Kind.Should().NotBe(series.Extremes[i - 1].Kind);
            (series.Extremes[i].Time - series.Extremes[i - 1].Time).TotalHours.Should().BeInRange(4.5, 8);
        }
        series.Predicted.Should().OnlyContain(p => p.Level > -1 && p.Level < 6);
    }

    [Test]
    public void Span_starts_two_hours_before_the_hour_and_runs_a_day()
    {
        var (from, to) = TideService.Span(Fixtures.Anchor);
        from.Should().Be(Fixtures.At(30, 10, 0));
        (to - from).Should().Be(TimeSpan.FromHours(24));
    }

    [Test]
    public void Parses_iwls_points_and_classifies_hilo()
    {
        const string json = """
            [{"eventDate":"2026-11-30T19:54:00Z","qcFlagCode":"1","value":3.92,"timeSeriesId":"x","reviewed":false},
             {"eventDate":"2026-11-30T13:42:00Z","qcFlagCode":"1","value":0.62,"timeSeriesId":"x","reviewed":false},
             {"eventDate":"2026-12-01T02:06:00Z","qcFlagCode":"1","value":0.71,"timeSeriesId":"x","reviewed":false},
             {"eventDate":"2026-12-01T08:18:00Z","qcFlagCode":"1","value":null,"timeSeriesId":"x","reviewed":false}]
            """;
        var raw = JsonSerializer.Deserialize(json, IwlsJsonContext.Default.ListIwlsPoint)!;
        var points = TideService.Parse(raw);

        points.Should().HaveCount(3, "null values are dropped");
        points.Should().BeInAscendingOrder(p => p.Time);

        var extremes = TideService.ClassifyExtremes(points, Fixtures.Est);
        extremes.Select(e => e.Kind).Should().Equal(TideKind.Low, TideKind.High, TideKind.Low);
        extremes[1].Time.Should().Be(Fixtures.At(30, 14, 54));
    }

    [Test]
    public void Downsample_keeps_one_point_per_step()
    {
        var start = Fixtures.Anchor;
        var minute = Enumerable.Range(0, 61).Select(i => new TidePoint(start.AddMinutes(i), i)).ToList();
        var ten = TideService.Downsample(minute, TimeSpan.FromMinutes(10), Fixtures.Est);
        ten.Select(p => p.Level).Should().Equal(0, 10, 20, 30, 40, 50, 60);
    }
}
