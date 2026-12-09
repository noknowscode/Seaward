namespace UnoSurvey.Presentation;

public partial record AlongModel(IClock Clock, ISurveyService Survey, IPlanStore Store)
{
    /// <summary>True while the section shows the echogram; false for the temperature field.</summary>
    public IState<bool> Echo => State.Value(this, () => false);

    public IFeed<LineBoard> Board => Feed
        .Combine(
            Feed.Async(Survey.GetLineAsync),
            Feed.Async(Store.GetPlanAsync),
            Feed.AsyncEnumerable(Store.Added.Watch),
            Feed.AsyncEnumerable(Store.Done.Watch),
            Echo)
        .Select(t =>
        {
            var (line, plan, added, done, echo) = t;
            var next = Boards.AllEvents(plan, added).FirstOrDefault(e => !done.Contains(e.Id) && e.Station.StartsWith("P-", StringComparison.Ordinal));
            return Boards.Line(line, next, echo, Survey.EchogramStart);
        });

    public ValueTask ShowTemperature(CancellationToken ct) => Echo.UpdateAsync(_ => false, ct);

    public ValueTask ShowEchogram(CancellationToken ct) => Echo.UpdateAsync(_ => true, ct);
}
