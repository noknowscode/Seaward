using System.Globalization;

namespace UnoSurvey.Presentation;

public partial record TodayModel(
    IClock Clock,
    ITideService Tides,
    IPlanStore Store,
    IHeadingService Heading,
    ISurveyService Survey,
    INavigator Navigator)
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public IFeed<ClockView> Header => Feed.AsyncEnumerable(Clock.Minutes).Select(now => Boards.Clock(now, Clock.Zone));

    public IFeed<NavReading> Nav => Feed.AsyncEnumerable(Heading.Readings);

    /// <summary>Search text (header field). Filters the plan.</summary>
    public IState<string> Query => State.Value(this, () => string.Empty);

    /// <summary>Phone header: the search field is tucked behind the magnifier.</summary>
    public IState<bool> SearchOpen => State.Value(this, () => false);

    /// <summary>Text in the "Add an event" row.</summary>
    public IState<string> Draft => State.Value(this, () => string.Empty);

    /// <summary>Group keys the crew folded away.</summary>
    public IState<ImmutableHashSet<string>> Collapsed => State.Value(this, () => ImmutableHashSet<string>.Empty);

    /// <summary>Along SL-04 sheet: 0 = temperature, 1 = echogram.</summary>
    public IState<int> TrackIndex => State.Value(this, () => 0);

    public IFeed<PlanBoard> Board => Feed
        .Combine(
            Feed.Async(Store.GetPlanAsync),
            Feed.AsyncEnumerable(Store.Added.Watch),
            Feed.AsyncEnumerable(Store.Done.Watch),
            Collapsed,
            Feed.AsyncEnumerable(Store.View.Watch),
            Query)
        .Select(t => Boards.Plan(t.Item1, t.Item2, t.Item3, t.Item4, t.Item5, t.Item6));

    public IFeed<NextStop> Next => Feed
        .Combine(Board, Feed.AsyncEnumerable(Clock.Minutes), Feed.Async(Survey.GetLineAsync))
        .Select(t => Boards.Next(t.Item1.Next, t.Item2, t.Item3));

    public IFeed<TideChartData> Chart => Feed
        .Combine(
            Feed.Async(Tides.GetAsync),
            Feed.Async(Store.GetPlanAsync),
            Feed.AsyncEnumerable(Store.Added.Watch),
            Feed.AsyncEnumerable(Store.Done.Watch),
            Feed.AsyncEnumerable(Clock.Minutes))
        .Select(t => Boards.Chart(t.Item1, t.Item2, t.Item3, t.Item4, t.Item5));

    public IFeed<LineBoard> Along => Feed
        .Combine(Feed.Async(Survey.GetLineAsync), Feed.AsyncEnumerable(Store.View.Watch))
        .Select(t => Boards.Line(t.Item1, null, t.Item2, Survey.EchogramStart));

    public void ToggleDone(PlanRow row)
        => Store.Done.Update(done => done.Contains(row.Id) ? done.Remove(row.Id) : done.Add(row.Id));

    public async ValueTask ToggleGroup(PlanGroupView group, CancellationToken ct)
    {
        var key = group.Key.ToString(Inv);
        await Collapsed.UpdateAsync(c => (c ?? ImmutableHashSet<string>.Empty) is var set && set.Contains(key) ? set.Remove(key) : set.Add(key), ct);
    }

    public async ValueTask ToggleAll(CancellationToken ct)
    {
        var board = await Board;
        if (board is null)
        {
            return;
        }
        var keys = board.Groups.Select(g => g.Key.ToString(Inv)).ToImmutableHashSet();
        await Collapsed.UpdateAsync(c => board.Groups.All(g => g.IsCollapsed) ? ImmutableHashSet<string>.Empty : keys, ct);
    }

    public async ValueTask ToggleSearch(CancellationToken ct)
    {
        var open = await SearchOpen;
        if (open)
        {
            await Query.UpdateAsync(_ => string.Empty, ct);
        }
        await SearchOpen.UpdateAsync(o => !o, ct);
    }

    /// <summary>Schedules a new job in the next usable window.</summary>
    public async ValueTask AddEvent(string text, CancellationToken ct)
    {
        var title = (text ?? string.Empty).Trim();
        if (title.Length == 0)
        {
            return;
        }
        var chart = await Chart;
        if (chart is null)
        {
            return;
        }
        var (time, window) = PlanBuilder.NextSlot(Clock.Now, chart.Windows, chart.Front);
        Store.Added.Update(list => list.Add(new PlanEvent(
            $"+{list.Count + 1}", time, title, $"Added · {Boards.WindowChip(window)} window", "SL-04", window)));
        await Draft.UpdateAsync(_ => string.Empty, ct);
    }

    /// <summary>Bridge log: records the ship's position and heading now, as a done entry.</summary>
    public async ValueTask LogEvent(CancellationToken ct)
    {
        var nav = await Nav;
        var line = await Survey.GetLineAsync(ct);
        var now = Clock.Now;
        var detail = nav is null
            ? $"{line.ShipNm.ToString("0.0", Inv)} nm on {line.Name}"
            : $"{line.ShipNm.ToString("0.0", Inv)} nm on {line.Name} · {nav.HeadingRounded:000}° · {nav.SpeedOverGround.ToString("0.0", Inv)} kn";
        var added = Store.Added.Update(list => list.Add(new PlanEvent(
            $"L{list.Count(e => e.Logged) + 1}", now, "Position logged", detail, line.Name, WindowKind.BeforeFront, Logged: true)));
        var id = added[^1].Id;
        Store.Done.Update(d => d.Add(id));
    }

    /// <summary>A window chip on a plan row opens the windows it was checked against.</summary>
    public async ValueTask OpenWindows(CancellationToken ct)
        => await Navigator.NavigateRouteAsync(this, "Windows", cancellation: ct);

    public async ValueTask ClearFilter(CancellationToken ct)
    {
        Store.View.Update(_ => SavedView.None);
        await Query.UpdateAsync(_ => string.Empty, ct);
    }
}
