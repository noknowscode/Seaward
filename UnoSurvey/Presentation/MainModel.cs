namespace UnoSurvey.Presentation;

/// <summary>Shell: sidebar counts, saved views and the watch roster.</summary>
public partial record MainModel(IClock Clock, IPlanStore Store, ISurveyService Survey, INavigator Navigator)
{
    public IFeed<IImmutableList<WatchRow>> Watches => Feed.AsyncEnumerable(Clock.Minutes).Select(Boards.Watches);

    public IFeed<SavedViews> Views => Feed
        .Combine(
            Feed.Async(Store.GetPlanAsync),
            Feed.AsyncEnumerable(Store.Added.Watch),
            Feed.AsyncEnumerable(Store.Done.Watch),
            Feed.AsyncEnumerable(Store.View.Watch),
            Feed.Async(Survey.GetLineAsync))
        .Select(t =>
        {
            var (plan, added, done, view, line) = t;
            var events = Boards.AllEvents(plan, added);
            return new SavedViews(
                events.Count(e => !done.Contains(e.Id)),
                events.Count(e => Boards.Matches(e, SavedView.SlackOnly, "")),
                events.Count(e => Boards.Matches(e, SavedView.BeforeFront, "")),
                line.Casts.Count(c => c.Qc == QcStatus.Awaiting),
                view);
        });

    /// <summary>App-wide motion preference. Both switches bind it; each change is written through to <see cref="Motion"/>.</summary>
    public IState<bool> ReduceMotion => State.Value(this, () => Motion.Reduced).ForEach(ApplyMotion);

    private static ValueTask ApplyMotion(bool reduced, CancellationToken ct)
    {
        Motion.Reduced = reduced;
        return ValueTask.CompletedTask;
    }

    /// <summary>Saved views are filters: toggle one and go to the page it filters.</summary>
    public async ValueTask ShowView(string key, CancellationToken ct)
    {
        var view = Enum.TryParse<SavedView>(key, out var v) ? v : SavedView.None;
        var now = Store.View.Update(current => current == view ? SavedView.None : view);
        // "./" keeps the request inside Main's content region instead of replacing Main itself.
        var route = view == SavedView.AwaitingQc ? "./Along" : "./Today";
        if (now != SavedView.None)
        {
            await Navigator.NavigateRouteAsync(this, route, cancellation: ct);
        }
    }
}

public record SavedViews(int ToDo, int Slack, int Front, int AwaitingQc, SavedView Active)
{
    public bool IsSlack => Active == SavedView.SlackOnly;
    public bool IsFront => Active == SavedView.BeforeFront;
    public bool IsQc => Active == SavedView.AwaitingQc;
}
