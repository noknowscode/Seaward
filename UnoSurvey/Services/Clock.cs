using System.Runtime.CompilerServices;

namespace UnoSurvey.Services;

/// <summary>Ship's clock. Survey time is Eastern (Rimouski, Québec).</summary>
public interface IClock
{
    DateTimeOffset Now { get; }

    /// <summary>When this session started. The day's plan is built once against it.</summary>
    DateTimeOffset SessionStart { get; }

    TimeZoneInfo Zone { get; }

    /// <summary>Emits now, then at every minute boundary.</summary>
    IAsyncEnumerable<DateTimeOffset> Minutes(CancellationToken ct);
}

public sealed class SystemClock : IClock
{
    private readonly TimeSpan _offset;

    public SystemClock()
    {
        Zone = ResolveZone();
        // Screen captures can pin the ship's time of day (UNOSURVEY_NOW=21:40); the clock keeps running from there.
        if (TimeSpan.TryParse(Environment.GetEnvironmentVariable("UNOSURVEY_NOW"), out var pinned))
        {
            var real = Now;
            _offset = real.Date + pinned - real.DateTime;
        }
        SessionStart = Now;
    }

    public TimeZoneInfo Zone { get; }

    public DateTimeOffset SessionStart { get; }

    public DateTimeOffset Now => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow + _offset, Zone);

    public async IAsyncEnumerable<DateTimeOffset> Minutes([EnumeratorCancellation] CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var now = Now;
            yield return now;
            var wait = TimeSpan.FromSeconds(60 - now.Second) - TimeSpan.FromMilliseconds(now.Millisecond);
            try
            {
                await Task.Delay(wait + TimeSpan.FromMilliseconds(20), ct);
            }
            catch (OperationCanceledException)
            {
                yield break;
            }
        }
    }

    private static TimeZoneInfo ResolveZone()
    {
        foreach (var id in new[] { "America/Toronto", "Eastern Standard Time", "America/New_York" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (Exception)
            {
                // try the next id (IANA on Linux/WASM/Android, Windows ids on Win32)
            }
        }
        return TimeZoneInfo.CreateCustomTimeZone("EST", TimeSpan.FromHours(-5), "Eastern", "EST");
    }
}

public static class ClockText
{
    public static string ZoneAbbrev(TimeZoneInfo zone, DateTimeOffset t)
        => zone.IsDaylightSavingTime(t) ? "EDT" : "EST";

    public static DateTimeOffset RoundUp(DateTimeOffset t, int minutes)
    {
        var step = TimeSpan.FromMinutes(minutes).Ticks;
        var ticks = (t.Ticks + step - 1) / step * step;
        return new DateTimeOffset(ticks, t.Offset);
    }

    public static DateTimeOffset Round(DateTimeOffset t, int minutes)
    {
        var step = TimeSpan.FromMinutes(minutes).Ticks;
        var ticks = (t.Ticks + step / 2) / step * step;
        return new DateTimeOffset(ticks, t.Offset);
    }

    public static DateTimeOffset TruncateToHour(DateTimeOffset t)
        => new(t.Year, t.Month, t.Day, t.Hour, 0, 0, t.Offset);

    /// <summary>"1 h 15 m", "8 h 45 m", "12 m".</summary>
    public static string Span(TimeSpan span)
    {
        if (span < TimeSpan.Zero)
        {
            span = TimeSpan.Zero;
        }
        var total = (int)Math.Round(span.TotalMinutes);
        var h = total / 60;
        var m = total % 60;
        return h > 0 ? $"{h} h {m:00} m" : $"{m} m";
    }
}
