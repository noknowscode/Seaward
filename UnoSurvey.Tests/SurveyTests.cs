namespace UnoSurvey.Tests;

public class SurveyTests
{
    private static readonly SurveyLine Line = SurveyService.Build(Fixtures.Anchor);

    [Test]
    public void Casts_are_timed_back_from_the_session_start()
    {
        Line.Casts.Select(c => c.Time.ToString("HH:mm MMM d")).Should().Equal(
            "08:15 Nov 29", "12:50 Nov 29", "18:30 Nov 29", "02:05 Nov 30", "09:40 Nov 30");
        Line.Casts.Select(c => c.MaxDepth).Should().Equal(73, 116, 263, 323, 209);
        Line.Progress.Should().BeApproximately(0.696, 0.001);
    }

    [Test]
    public void Section_is_drawn_only_where_casts_reached()
    {
        SectionField.Interpolated(Line.Casts, 45, 50).Should().Be(double.NaN, "past the last cast is unsurveyed");
        SectionField.Interpolated(Line.Casts, 10, 300).Should().Be(double.NaN, "below the seabed");
        SectionField.Interpolated(Line.Casts, 25, 100).Should().BeInRange(-0.5, 6.5);
    }

    [Test]
    public void Interpolates_linearly_between_neighbouring_casts()
    {
        var a = Line.Casts[1];
        var b = Line.Casts[2];
        var mid = (a.DistanceNm + b.DistanceNm) / 2;
        var expected = (SectionField.Temperature(a.DistanceNm, 60) + SectionField.Temperature(b.DistanceNm, 60)) / 2;
        SectionField.Interpolated(Line.Casts, mid, 60).Should().BeApproximately(expected, 1e-9);
    }

    [Test]
    public void Bands_cover_the_colour_ramp()
    {
        SectionField.Band(-0.4).Should().Be(0);
        SectionField.Band(6.3).Should().Be(8);
        SectionField.Band(9).Should().Be(8);
    }

    [Test]
    public void Gyro_sways_around_the_course()
    {
        for (var t = 0.0; t < 60; t += 1.2)
        {
            var r = HeadingService.Sample(t, Fixtures.Anchor);
            r.Heading.Should().BeInRange(59, 66);
            r.OnCourse.Should().BeTrue();
        }
        Angle.Delta(359, 1).Should().Be(-2);
        Angle.Delta(1, 359).Should().Be(2);
    }
}
