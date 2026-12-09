using System.Globalization;

namespace UnoSurvey.Presentation;

/// <summary>
/// Today: the deck's current job, the next one and its checks, conditions at the ship, the water for the plan day,
/// the day's list and the section along SL-04. Done marks and log entries live in <see cref="IPlanStore"/>.
/// </summary>
public partial record TodayModel(IClock Clock, ITideService Tides, IPlanStore Store, ISurveyService Survey, INavigator Navigator)
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly TimeSpan ToastFor = TimeSpan.FromSeconds(4);

    private int _toastId;

    /// <summary>Search text: filters the day's list.</summary>
    public IState<string> Query => State.Value(this, () => string.Empty);

    /// <summary>Groups the crew opened or folded against their default.</summary>
    public IState<ImmutableHashSet<string>> Toggled => State.Value(this, () => ImmutableHashSet<string>.Empty);

    /// <summary>Along SL-04: false shows temperature, true the echogram.</summary>
    public IState<bool> Echo => State.Value(this, () => false);

    public IState<PageToast> Toast => State.Value(this, () => PageToast.None);

    public IFeed<TodayView> View => Feed
        .Combine(
            Feed.AsyncEnumerable(Clock.Minutes),
            Feed.Async(Tides.GetAsync),
            Feed.AsyncEnumerable(Store.Book.Watch),
            Feed.Async(Survey.GetLineAsync),
            Echo)
        .Select(t => TodayViews.Build(Voyage.Build(t.Item1, t.Item2.Extremes, t.Item3.Placements), t.Item2, t.Item4, Clock.SessionStart, Clock.Zone, t.Item5));

    public IFeed<TodayPlan> Plan => Feed
        .Combine(
            Feed.AsyncEnumerable(Clock.Minutes),
            Feed.Async(Tides.GetAsync),
            Feed.AsyncEnumerable(Store.Book.Watch),
            Feed.AsyncEnumerable(Store.Done.Watch),
            Feed.AsyncEnumerable(Store.Added.Watch),
            Toggled,
            Query)
        .Select(t => TodayViews.Plan(Voyage.Build(t.Item1, t.Item2.Extremes, t.Item3.Placements), t.Item2.Extremes, t.Item4, t.Item5, t.Item6, t.Item7));

    /// <summary>Marks a row against the clock, or takes the mark back.</summary>
    public void ToggleDone(string id)
        => Store.Done.Update(done => done.Contains(id) ? done.Remove(id) : done.Add(id));

    public ValueTask ToggleGroup(string key, CancellationToken ct)
        => Toggled.UpdateAsync(set => (set ?? ImmutableHashSet<string>.Empty) is var s && s.Contains(key) ? s.Remove(key) : s.Add(key), ct);

    public ValueTask ShowTemperature(CancellationToken ct) => Echo.UpdateAsync(_ => false, ct);

    public ValueTask ShowEchogram(CancellationToken ct) => Echo.UpdateAsync(_ => true, ct);

    /// <summary>Logs the ship's place now as a done entry in the day's list.</summary>
    public async ValueTask LogEvent(CancellationToken ct)
    {
        var v = await VoyageAsync(ct);
        var nm = Voyage.ShipNm(v.Activities, v.Now);
        var station = Voyage.StationAt(nm);
        var where = station ?? $"{nm.ToString("0.0", Inv)} nm";
        var (dir, kn) = Voyage.Wind(v.Night.Start, v.Now);
        Store.Added.Update(list => list.Add(new PlanEvent(
            $"L{list.Count + 1}", v.Now, "Position logged", $"{nm.ToString("0.0", Inv)} nm on SL-04 · {TodayViews.Position(nm)} · {dir} {kn} kn",
            station ?? "SL-04", WindowKind.BeforeFront, Logged: true)));
        await ShowAsync($"Logged at {v.Now.ToString("HH:mm", Inv)}, {where}.", ct);
    }

    /// <summary>Tells the bosun and the deck watch what comes next.</summary>
    public async ValueTask Brief(CancellationToken ct)
    {
        var v = await VoyageAsync(ct);
        var next = v.Activities.FirstOrDefault(a => a.Lane == Lane.Deck && a.Start > v.Now);
        await ShowAsync(next is null
            ? "Nothing to brief: no more deck work today."
            : $"Brief sent to the bosun and the deck watch: {next.LongTitle} at {next.Start.ToString("HH:mm", Inv)}.", ct);
    }

    /// <summary>The next job's windows live in the night plan.</summary>
    public async ValueTask OpenJob(CancellationToken ct)
        => await Navigator.NavigateRouteAsync(this, "Plan", cancellation: ct);

    public async ValueTask ClearQuery(CancellationToken ct) => await Query.UpdateAsync(_ => string.Empty, ct);

    public ValueTask DismissToast(CancellationToken ct) => Toast.UpdateAsync(t => (t ?? PageToast.None) with { Show = false }, ct);

    private async ValueTask<VoyageState> VoyageAsync(CancellationToken ct)
    {
        var tides = await Tides.GetAsync(ct);
        return Voyage.Build(Clock.Now, tides.Extremes, Store.Book.Value.Placements);
    }

    private async ValueTask ShowAsync(string text, CancellationToken ct)
    {
        var id = Interlocked.Increment(ref _toastId);
        await Toast.UpdateAsync(_ => new PageToast(id, text, false, true), ct);
        _ = ExpireAsync(id);
    }

    private async Task ExpireAsync(int id)
    {
        await Task.Delay(ToastFor);
        await Toast.UpdateAsync(t => t is not null && t.Id == id ? t with { Show = false } : t ?? PageToast.None, CancellationToken.None);
    }
}
