namespace UnoSurvey.Presentation;

/// <summary>Shell: the mast rail's hoist card, queue count, watches at the cursor, motion and theme preferences.</summary>
public partial record MainModel(IClock Clock, ITideService Tides, IPlanStore Store)
{
    public IFeed<RailView> Rail => Feed
        .Combine(
            Feed.AsyncEnumerable(Clock.Minutes),
            Feed.Async(Tides.GetAsync),
            Feed.AsyncEnumerable(Store.Book.Watch),
            Feed.AsyncEnumerable(Store.Theme.Watch),
            Feed.AsyncEnumerable(Store.Cursor.Watch))
        .Select(t => Rails.Build(Voyage.Build(t.Item1, t.Item2.Extremes, t.Item3.Placements), t.Item4, t.Item5));

    /// <summary>App-wide motion preference, written through to <see cref="Motion"/>.</summary>
    public IState<bool> ReduceMotion => State.Value(this, () => Motion.Reduced).ForEach(ApplyMotion);

    /// <summary>Theme switch: 0 Auto, 1 Day, 2 Night. The store is the one writer the rail and pages read.</summary>
    public IState<int> ThemeIndex => State.Value(this, () => (int)Store.Theme.Value).ForEach(ApplyTheme);

    private static ValueTask ApplyMotion(bool reduced, CancellationToken ct)
    {
        Motion.Reduced = reduced;
        return ValueTask.CompletedTask;
    }

    private ValueTask ApplyTheme(int index, CancellationToken ct)
    {
        if (Enum.IsDefined(typeof(ThemeChoice), index))
        {
            Store.Theme.Update(_ => (ThemeChoice)index);
        }
        return ValueTask.CompletedTask;
    }
}
