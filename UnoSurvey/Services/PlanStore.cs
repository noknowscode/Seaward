namespace UnoSurvey.Services;

public enum SavedView { None, SlackOnly, BeforeFront, AwaitingQc }

/// <summary>Crew edits to the day, shared by every page: done marks, added and logged jobs, the saved view.</summary>
public interface IPlanStore
{
    Signal<ImmutableHashSet<string>> Done { get; }
    Signal<ImmutableList<PlanEvent>> Added { get; }
    Signal<SavedView> View { get; }

    /// <summary>The base plan, built once from the session start and the first tide fetch.</summary>
    ValueTask<DayPlan> GetPlanAsync(CancellationToken ct);
}

public sealed class PlanStore(IClock clock, ITideService tides) : IPlanStore
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DayPlan? _plan;

    public Signal<ImmutableHashSet<string>> Done { get; } = new(ImmutableHashSet<string>.Empty);
    public Signal<ImmutableList<PlanEvent>> Added { get; } = new(ImmutableList<PlanEvent>.Empty);
    public Signal<SavedView> View { get; } = new(SavedView.None);

    public async ValueTask<DayPlan> GetPlanAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (_plan is null)
            {
                var tide = await tides.GetAsync(ct);
                _plan = PlanBuilder.Build(clock.SessionStart, tide.Extremes);
            }
            return _plan;
        }
        finally
        {
            _gate.Release();
        }
    }
}
