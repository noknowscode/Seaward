namespace UnoSurvey.Presentation;

public partial record AlongModel(IClock Clock, ISurveyService Survey, IPlanStore Store)
{
    public IFeed<ClockView> Header => Feed.AsyncEnumerable(Clock.Minutes).Select(now => Boards.Clock(now, Clock.Zone));

    /// <summary>0 = temperature section, 1 = echogram.</summary>
    public IState<int> TrackIndex => State.Value(this, () => 0);

    public IFeed<LineBoard> Board => Feed
        .Combine(
            Feed.Async(Survey.GetLineAsync),
            Feed.Async(Store.GetPlanAsync),
            Feed.AsyncEnumerable(Store.Added.Watch),
            Feed.AsyncEnumerable(Store.Done.Watch),
            Feed.AsyncEnumerable(Store.View.Watch))
        .Select(t =>
        {
            var (line, plan, added, done, view) = t;
            var next = Boards.AllEvents(plan, added).FirstOrDefault(e => !done.Contains(e.Id) && e.Station.StartsWith("P-", StringComparison.Ordinal));
            return Boards.Line(line, next, view, Survey.EchogramStart);
        });

    public void ClearFilter() => Store.View.Update(_ => SavedView.None);
}
