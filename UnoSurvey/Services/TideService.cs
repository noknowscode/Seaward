using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace UnoSurvey.Services;

public interface ITideService
{
    /// <summary>Observed and predicted water levels for the chart span around now. Falls back to the harmonic model offline.</summary>
    ValueTask<TideSeries> GetAsync(CancellationToken ct);
}

/// <summary>
/// Canadian Hydrographic Service IWLS API, Rimouski (station 02985).
/// wlo = observed, wlp = predicted (1-minute), wlp-hilo = predicted highs and lows.
/// </summary>
public sealed class TideService(IHttpClientFactory http, IClock clock, ILogger<TideService> logger) : ITideService
{
    public const string ClientName = "iwls";
    public const string StationId = "5cebf1e03d0f4a073c4bbd92";
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(10);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private TideSeries? _cached;

    public static (DateTimeOffset From, DateTimeOffset To) Span(DateTimeOffset now)
    {
        var from = ClockText.TruncateToHour(now).AddHours(-2);
        return (from, from.AddHours(24));
    }

    /// <summary>
    /// What one fetch covers: last night's cycle (for Today's overnight rows) through the end of tonight's plan,
    /// and the Windows chart's span, whichever reaches further.
    /// </summary>
    public static (DateTimeOffset From, DateTimeOffset To) FetchSpan(DateTimeOffset now)
    {
        var night = Voyage.NightStart(now);
        var (_, chartTo) = Span(now);
        var to = night.AddHours(19);
        return (night.AddHours(-25), chartTo > to ? chartTo : to);
    }

    public async ValueTask<TideSeries> GetAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var now = clock.Now;
            if (_cached is { } c && now - c.FetchedAt < CacheFor)
            {
                return c;
            }

            var (from, to) = FetchSpan(now);
            _cached = await FetchLiveAsync(now, from, to, ct) ?? HarmonicTide.Build(now, from, to);
            return _cached;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<TideSeries?> FetchLiveAsync(DateTimeOffset now, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            var client = http.CreateClient(ClientName);

            var predictedTask = GetSeriesAsync(client, "wlp", from.AddHours(-1), to.AddHours(1), timeout.Token);
            var extremesTask = GetSeriesAsync(client, "wlp-hilo", from.AddHours(-7), to.AddHours(7), timeout.Token);
            var observedTask = GetSeriesAsync(client, "wlo", from.AddHours(-1), now, timeout.Token);

            var predictedRaw = await predictedTask;
            var extremesRaw = await extremesTask;
            IReadOnlyList<IwlsPoint> observedRaw;
            try
            {
                observedRaw = await observedTask;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "IWLS observations unavailable; showing predictions only");
                observedRaw = [];
            }

            if (predictedRaw.Count < 10)
            {
                return null;
            }

            var predicted = Downsample(Parse(predictedRaw), TimeSpan.FromMinutes(10), now.Offset);
            var observed = Downsample(Parse(observedRaw), TimeSpan.FromMinutes(3), now.Offset)
                .Where(p => p.Time <= now).ToImmutableList();
            var extremes = ClassifyExtremes(Parse(extremesRaw), now.Offset);

            return new TideSeries("Rimouski", observed, predicted, extremes, TideSource.Live, now);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "IWLS unreachable; using the harmonic tide model");
            return null;
        }
    }

    private static async Task<IReadOnlyList<IwlsPoint>> GetSeriesAsync(HttpClient client, string code, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        var url = string.Create(CultureInfo.InvariantCulture,
            $"api/v1/stations/{StationId}/data?time-series-code={code}&from={Iso(from)}&to={Iso(to)}");
        var points = await client.GetFromJsonAsync(url, IwlsJsonContext.Default.ListIwlsPoint, ct);
        return points ?? [];
    }

    private static string Iso(DateTimeOffset t)
        => t.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    internal static List<TidePoint> Parse(IEnumerable<IwlsPoint> raw)
        => raw.Where(p => p.Value is not null)
              .Select(p => new TidePoint(DateTimeOffset.Parse(p.EventDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal), p.Value!.Value))
              .OrderBy(p => p.Time)
              .ToList();

    internal static IImmutableList<TidePoint> Downsample(IReadOnlyList<TidePoint> points, TimeSpan step, TimeSpan offset)
    {
        var list = ImmutableList.CreateBuilder<TidePoint>();
        DateTimeOffset? last = null;
        foreach (var p in points)
        {
            if (last is null || p.Time - last.Value >= step)
            {
                list.Add(p with { Time = p.Time.ToOffset(offset) });
                last = p.Time;
            }
        }
        return list.ToImmutable();
    }

    /// <summary>wlp-hilo gives extremes without a kind: a point higher than both neighbours is a high.</summary>
    internal static IImmutableList<TideExtreme> ClassifyExtremes(IReadOnlyList<TidePoint> points, TimeSpan offset)
    {
        var list = ImmutableList.CreateBuilder<TideExtreme>();
        for (var i = 0; i < points.Count; i++)
        {
            var prev = i > 0 ? points[i - 1].Level : (double?)null;
            var next = i < points.Count - 1 ? points[i + 1].Level : (double?)null;
            var neighbour = prev ?? next;
            if (neighbour is null)
            {
                continue;
            }
            var kind = points[i].Level > neighbour ? TideKind.High : TideKind.Low;
            list.Add(new TideExtreme(points[i].Time.ToOffset(offset), points[i].Level, kind));
        }
        return list.ToImmutable();
    }
}

public sealed record IwlsPoint(
    [property: JsonPropertyName("eventDate")] string EventDate,
    [property: JsonPropertyName("value")] double? Value);

[JsonSerializable(typeof(List<IwlsPoint>))]
internal sealed partial class IwlsJsonContext : JsonSerializerContext;
