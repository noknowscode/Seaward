namespace UnoSurvey.Presentation;

/// <summary>A cursor move from the timeline: minutes after 18:00, whether a pointer is still on it, and whether to snap to 5 minutes.</summary>
public sealed record CursorMove(double Minutes, bool Live, bool Snap);

/// <summary>
/// The night plan: tonight's water, the queue of stations to place, the inspector and the send to the bridge.
/// The plan book and the cursor live in <see cref="IPlanStore"/> so the rail and Today read the same night.
/// </summary>
public partial record NightPlanModel(IClock Clock, ITideService Tides, IPlanStore Store)
{
    private static readonly TimeSpan ToastFor = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan SendFor = TimeSpan.FromMilliseconds(1400);

    private int _toastId;

    /// <summary>The open job in the inspector, or "".</summary>
    public IState<string> Selected => State.Value(this, () => string.Empty);

    /// <summary>The segment chosen in the inspector, or "".</summary>
    public IState<string> Choice => State.Value(this, () => string.Empty);

    public IState<PageToast> Toast => State.Value(this, () => PageToast.None);

    public IFeed<NightView> View => Feed
        .Combine(
            Feed.AsyncEnumerable(Clock.Minutes),
            Feed.Async(Tides.GetAsync),
            Feed.AsyncEnumerable(Store.Book.Watch),
            Selected,
            Choice)
        .Select(t => NightViews.Build(Voyage.Build(t.Item1, t.Item2.Extremes, t.Item3.Placements), t.Item2, t.Item3, t.Item4, t.Item5));

    public IFeed<CursorView> At => Feed
        .Combine(
            Feed.AsyncEnumerable(Clock.Minutes),
            Feed.Async(Tides.GetAsync),
            Feed.AsyncEnumerable(Store.Book.Watch),
            Feed.AsyncEnumerable(Store.Cursor.Watch))
        .Select(t => NightViews.At(Voyage.Build(t.Item1, t.Item2.Extremes, t.Item3.Placements), t.Item2, t.Item4));

    // ------------------------------------------------------------ inspector

    public async ValueTask Open(string jobId, CancellationToken ct)
    {
        var v = await VoyageAsync(ct);
        if (!v.Queue.Contains(jobId))
        {
            return;
        }
        var first = Voyage.FirstFit(Voyage.Job(jobId), v.NightPlan, v.Night);
        await Selected.UpdateAsync(_ => jobId, ct);
        await Choice.UpdateAsync(_ => first?.Segment.Id ?? string.Empty, ct);
        if (first is not null)
        {
            Store.Cursor.Update(_ => new TimeCursor(first.Fit.Start));
        }
    }

    public async ValueTask Close(CancellationToken ct)
    {
        await Selected.UpdateAsync(_ => string.Empty, ct);
        await Choice.UpdateAsync(_ => string.Empty, ct);
    }

    public async ValueTask Pick(OptionRow row, CancellationToken ct)
    {
        if (!row.Fits)
        {
            return;
        }
        var job = await Selected;
        if (string.IsNullOrEmpty(job))
        {
            return;
        }
        var v = await VoyageAsync(ct);
        var option = Voyage.Options(Voyage.Job(job), v.NightPlan, v.Night).FirstOrDefault(o => o.Segment.Id == row.SegmentId);
        await Choice.UpdateAsync(_ => row.SegmentId, ct);
        if (option is { Fit.Fits: true })
        {
            Store.Cursor.Update(_ => new TimeCursor(option.Fit.Start));
        }
    }

    public async ValueTask PlaceSelected(CancellationToken ct)
    {
        var job = await Selected;
        var choice = await Choice;
        if (string.IsNullOrEmpty(job) || string.IsNullOrEmpty(choice))
        {
            return;
        }
        await PlaceAsync(new DropRequest(job, choice), ct);
    }

    // ------------------------------------------------------------ queue

    /// <summary>A card dropped on a segment: placed at the segment's fit, or refused with the reason.</summary>
    public ValueTask Drop(DropRequest request, CancellationToken ct) => PlaceAsync(request, ct);

    public async ValueTask PlaceAll(CancellationToken ct)
    {
        var v = await VoyageAsync(ct);
        var batch = Voyage.PlaceAll(v.Queue, v.NightPlan, v.Night);
        if (batch.Count == 0)
        {
            return;
        }
        Store.Book.Update(b => b.Place(batch));
        await Close(ct);
        await ShowAsync(NightViews.PlacedAll(batch.Count), undo: true, ct);
    }

    public async ValueTask Undo(CancellationToken ct)
    {
        var book = Store.Book.Value;
        if (!book.CanUndo)
        {
            return;
        }
        var batch = book.History[^1];
        Store.Book.Update(b => b.Undo());
        await ShowAsync(NightViews.Undone(batch), undo: false, ct);
    }

    public async ValueTask Send(CancellationToken ct)
    {
        if (!Store.Book.Value.CanSend)
        {
            return;
        }
        Store.Book.Update(b => b.BeginSend());
        await Toast.UpdateAsync(_ => PageToast.None, ct);
        await Task.Delay(SendFor, ct);
        // A placement while the plan was on its way sets it back to unsent; that send no longer stands.
        Store.Book.Update(b => b.Send == SendState.Sending ? b.Sent() : b);
    }

    public async ValueTask PickStation(string station, CancellationToken ct)
    {
        var v = await VoyageAsync(ct);
        var (job, message) = NightViews.PickStation(v, station);
        if (job is not null)
        {
            await Open(job, ct);
        }
        else
        {
            await ShowAsync(message, undo: false, ct);
        }
    }

    // ------------------------------------------------------------ cursor

    public void MoveCursor(CursorMove move)
    {
        var start = Voyage.NightStart(Clock.Now);
        var minutes = Math.Clamp(move.Snap ? Math.Round(move.Minutes / 5) * 5 : move.Minutes, 0, VoyageNight.SpanMinutes);
        Store.Cursor.Update(_ => new TimeCursor(start.AddMinutes(minutes), move.Live));
    }

    /// <summary>Lets go of a live cursor where it stands.</summary>
    public void SettleCursor() => Store.Cursor.Update(c => c with { Live = false });

    public async ValueTask Jump(string which, CancellationToken ct)
    {
        var v = await VoyageAsync(ct);
        var at = NightViews.Jump(v.Night, which);
        Store.Cursor.Update(_ => at is null ? TimeCursor.FollowNow : new TimeCursor(at));
    }

    public ValueTask DismissToast(CancellationToken ct) => Toast.UpdateAsync(t => (t ?? PageToast.None) with { Show = false }, ct);

    // ------------------------------------------------------------ helpers

    private async ValueTask PlaceAsync(DropRequest request, CancellationToken ct)
    {
        var v = await VoyageAsync(ct);
        if (!v.Queue.Contains(request.JobId))
        {
            return;
        }
        var job = Voyage.Job(request.JobId);
        var seg = v.Night.Segments.FirstOrDefault(s => s.Id == request.SegmentId);
        if (seg is null)
        {
            return;
        }
        var fit = Voyage.Evaluate(job, seg, v.NightPlan, v.Night);
        if (!fit.Fits)
        {
            await ShowAsync(NightViews.Refused(job, fit.Reason), undo: false, ct);
            return;
        }
        Store.Book.Update(b => b.Place([new Placement(job.Id, v.Night.Start, fit.Start)]));
        Store.Cursor.Update(_ => new TimeCursor(fit.Start));
        await Close(ct);
        await ShowAsync(NightViews.Placed(job, seg, fit.Start), undo: true, ct);
    }

    private async ValueTask<VoyageState> VoyageAsync(CancellationToken ct)
    {
        var tides = await Tides.GetAsync(ct);
        return Voyage.Build(Clock.Now, tides.Extremes, Store.Book.Value.Placements);
    }

    private async ValueTask ShowAsync(string text, bool undo, CancellationToken ct)
    {
        var id = Interlocked.Increment(ref _toastId);
        await Toast.UpdateAsync(_ => new PageToast(id, text, undo, true), ct);
        _ = ExpireAsync(id);
    }

    private async Task ExpireAsync(int id)
    {
        await Task.Delay(ToastFor);
        await Toast.UpdateAsync(t => t is not null && t.Id == id ? t with { Show = false } : t ?? PageToast.None, CancellationToken.None);
    }
}
