namespace UnoSurvey.Presentation;

public partial record WindowsModel(IClock Clock, ITideService Tides, IPlanStore Store, INavigator Navigator)
{
    public IFeed<ClockView> Header => Feed.AsyncEnumerable(Clock.Minutes).Select(now => Boards.Clock(now, Clock.Zone));

    public IFeed<TideChartData> Chart => Feed
        .Combine(
            Feed.Async(Tides.GetAsync),
            Feed.Async(Store.GetPlanAsync),
            Feed.AsyncEnumerable(Store.Added.Watch),
            Feed.AsyncEnumerable(Store.Done.Watch),
            Feed.AsyncEnumerable(Clock.Minutes))
        .Select(t => Boards.Chart(t.Item1, t.Item2, t.Item3, t.Item4, t.Item5));

    public IFeed<WindowsBoard> Rows => Chart.Select(Boards.Windows);

    public async ValueTask OpenPlan(CancellationToken ct)
        => await Navigator.NavigateRouteAsync(this, "Today", cancellation: ct);
}
