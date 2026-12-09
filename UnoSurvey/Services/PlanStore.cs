namespace UnoSurvey.Services;

public enum SavedView { None, SlackOnly, BeforeFront, AwaitingQc }

public enum ThemeChoice { Auto, Day, Night }

public enum SendState { Idle, Sending, Sent }

/// <summary>
/// The night's placements with their undo batches and the bridge copy. One record so a place, an undo or a send
/// changes everything it touches at once. Pure: the tests drive it directly.
/// </summary>
public sealed record PlanBook(
    ImmutableList<Placement> Placements,
    ImmutableList<ImmutableList<Placement>> History,
    int Version,
    SendState Send,
    bool Dirty)
{
    /// <summary>The bridge holds version 4 of tonight's plan when the session starts.</summary>
    public static readonly PlanBook Empty = new([], [], 4, SendState.Idle, false);

    public bool CanSend => Dirty && Send != SendState.Sending;

    public bool CanUndo => History.Count > 0;

    public string SendLabel => Send switch
    {
        SendState.Sending => "Sending to the bridge…",
        SendState.Sent when !Dirty => $"Sent · v{Version}",
        _ => "Send plan to bridge",
    };

    public PlanBook Place(IReadOnlyCollection<Placement> batch)
        => batch.Count == 0
            ? this
            : this with
            {
                Placements = Placements.AddRange(batch),
                History = History.Add(batch.ToImmutableList()),
                Dirty = true,
                Send = SendState.Idle,
            };

    /// <summary>Takes back the last batch. The plan stays dirty while earlier batches remain unsent.</summary>
    public PlanBook Undo()
    {
        if (History.Count == 0)
        {
            return this;
        }
        var last = History[^1];
        return this with
        {
            Placements = Placements.RemoveAll(last.Contains),
            History = History.RemoveAt(History.Count - 1),
            Dirty = History.Count > 1,
        };
    }

    public PlanBook BeginSend() => CanSend ? this with { Send = SendState.Sending } : this;

    public PlanBook Sent() => this with { Send = SendState.Sent, Dirty = false, Version = Version + 1, History = [] };
}

/// <summary>Crew state shared by every page: tonight's plan, done marks, the timeline cursor and the theme choice.</summary>
public interface IPlanStore
{
    Signal<PlanBook> Book { get; }

    Signal<ImmutableHashSet<string>> Done { get; }

    Signal<ImmutableList<PlanEvent>> Added { get; }

    Signal<SavedView> View { get; }

    /// <summary>The night plan's cursor; null follows now. The rail's watch list reads it.</summary>
    Signal<DateTimeOffset?> Cursor { get; }

    Signal<ThemeChoice> Theme { get; }

    /// <summary>The base plan, built once from the session start and the first tide fetch.</summary>
    ValueTask<DayPlan> GetPlanAsync(CancellationToken ct);
}

public sealed class PlanStore(IClock clock, ITideService tides) : IPlanStore
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DayPlan? _plan;

    public Signal<PlanBook> Book { get; } = new(PlanBook.Empty);
    public Signal<ImmutableHashSet<string>> Done { get; } = new(ImmutableHashSet<string>.Empty);
    public Signal<ImmutableList<PlanEvent>> Added { get; } = new(ImmutableList<PlanEvent>.Empty);
    public Signal<SavedView> View { get; } = new(SavedView.None);
    public Signal<DateTimeOffset?> Cursor { get; } = new(null);
    public Signal<ThemeChoice> Theme { get; } = new(ThemeChoice.Auto);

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
