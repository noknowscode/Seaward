using System.Runtime.CompilerServices;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using UnoSurvey.Controls;
using Windows.Foundation;
using Windows.System;

namespace UnoSurvey.Presentation;

/// <summary>
/// The night plan's pointer and keyboard work: scrubbing the time cursor, dragging a queued station onto the water, and
/// keeping focus sensible around the inspector. Everything it decides goes back through the model's commands.
/// </summary>
public sealed partial class NightPlanPage : Page
{
    private static readonly TimeSpan Flight = TimeSpan.FromMilliseconds(440);
    private const double DragThreshold = 6;

    private readonly ConditionalWeakTable<UIElement, object> _hooked = [];
    private Press? _press;
    private SegmentFit? _hot;
    private bool _justDragged;
    private bool _scrubbing;
    private bool _shift;
    private double _lastMinutes = double.NaN;
    private string _lastJob = "";
    private Storyboard? _flight;

    public NightPlanPage()
    {
        InitializeComponent();
        Inspector.RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => OnInspectorToggled());
    }

    private NightPlanViewModel? Vm => DataContext as NightPlanViewModel;

    // ------------------------------------------------------------ the time cursor

    private void OnScrubStart(object sender, PointerRoutedEventArgs e)
    {
        if (_press is not null || !IsPrimary(e, Timeline))
        {
            return;
        }
        _scrubbing = Timeline.CapturePointer(e.Pointer);
        ScrubTo(e.GetCurrentPoint(Timeline).Position.X);
    }

    private void OnScrubMove(object sender, PointerRoutedEventArgs e)
    {
        if (_scrubbing)
        {
            ScrubTo(e.GetCurrentPoint(Timeline).Position.X);
        }
    }

    private void OnScrubEnd(object sender, PointerRoutedEventArgs e)
    {
        if (!_scrubbing)
        {
            return;
        }
        _scrubbing = false;
        _lastMinutes = double.NaN;
        Timeline.ReleasePointerCaptures();
        Vm?.SettleCursor.Execute(null);
    }

    private void ScrubTo(double x)
    {
        var minutes = Math.Round(Timeline.FractionAt(x) * VoyageNight.SpanMinutes / 5) * 5;
        if (minutes != _lastMinutes)
        {
            _lastMinutes = minutes;
            Vm?.MoveCursor.Execute(new CursorMove(minutes, Live: true, Snap: true));
        }
    }

    private void OnHandleLoaded(object sender, RoutedEventArgs e)
    {
        if (!Hook(CursorHandle))
        {
            return;
        }
        // The button handles its own presses; listen anyway so a drag on the handle scrubs.
        CursorHandle.AddHandler(PointerPressedEvent, new PointerEventHandler(OnScrubStart), true);
        CursorHandle.AddHandler(PointerMovedEvent, new PointerEventHandler(OnScrubMove), true);
        CursorHandle.AddHandler(PointerReleasedEvent, new PointerEventHandler(OnScrubEnd), true);
        CursorHandle.AddHandler(PointerCaptureLostEvent, new PointerEventHandler(OnScrubEnd), true);
        CursorHandle.AddHandler(KeyDownEvent, new KeyEventHandler(OnHandleKeyDown), true);
        CursorHandle.AddHandler(KeyUpEvent, new KeyEventHandler(OnHandleKeyUp), true);
    }

    /// <summary>←/→ move 15 minutes (Shift: an hour), Home and End go to the ends of the night, N goes back to now.</summary>
    private void OnHandleKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Shift or VirtualKey.LeftShift or VirtualKey.RightShift)
        {
            _shift = true;
            return;
        }
        var vm = Vm;
        if (vm is null)
        {
            return;
        }
        var now = CursorHandle.Tag is double m ? m : 0;
        var step = _shift ? 60 : 15;
        double? next = e.Key switch
        {
            VirtualKey.Left or VirtualKey.Down => now - step,
            VirtualKey.Right or VirtualKey.Up => now + step,
            VirtualKey.Home => 0,
            VirtualKey.End => VoyageNight.SpanMinutes,
            _ => null,
        };
        if (e.Key == VirtualKey.N)
        {
            vm.Jump.Execute("Now");
            e.Handled = true;
        }
        else if (next is { } minutes)
        {
            vm.MoveCursor.Execute(new CursorMove(minutes, Live: false, Snap: false));
            e.Handled = true;
        }
    }

    private void OnHandleKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Shift or VirtualKey.LeftShift or VirtualKey.RightShift)
        {
            _shift = false;
        }
    }

    // ------------------------------------------------------------ queue cards

    private void OnCardLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Button card || !Hook(card))
        {
            return;
        }
        card.AddHandler(PointerPressedEvent, new PointerEventHandler(OnCardPressed), true);
        card.AddHandler(PointerMovedEvent, new PointerEventHandler(OnCardMoved), true);
        card.AddHandler(PointerReleasedEvent, new PointerEventHandler(OnCardReleased), true);
        card.AddHandler(PointerCaptureLostEvent, new PointerEventHandler(OnCardLost), true);
        card.AddHandler(PointerCanceledEvent, new PointerEventHandler(OnCardLost), true);
    }

    private void OnCardClick(object sender, RoutedEventArgs e)
    {
        if (_justDragged)
        {
            _justDragged = false;
            return;
        }
        if (sender is Button { Tag: string job })
        {
            _lastJob = job;
            Vm?.Open.Execute(job);
        }
    }

    private void OnCardPressed(object sender, PointerRoutedEventArgs e)
    {
        // MVUX hands list items to the template as bindable proxies; the record rides in Value.
        if (_flight is not null || sender is not Button { DataContext: BindableQueueCardViewModel { Value: { } item } } card || !IsPrimary(e, card))
        {
            return;
        }
        _justDragged = false;
        var origin = card.TransformToVisual(GhostLayer).TransformPoint(new Point(0, 0));
        _press = new Press(card, item, e.GetCurrentPoint(GhostLayer).Position, origin,
            new Size(card.ActualWidth, Math.Min(card.ActualHeight, 76)));
    }

    private void OnCardMoved(object sender, PointerRoutedEventArgs e)
    {
        var p = _press;
        if (p is null)
        {
            return;
        }
        var at = e.GetCurrentPoint(GhostLayer).Position;
        var (dx, dy) = (at.X - p.Start.X, at.Y - p.Start.Y);
        if (!p.Moved)
        {
            if (Math.Abs(dx) + Math.Abs(dy) < DragThreshold)
            {
                return;
            }
            p.Moved = true;
            Lift(p);
        }
        MoveGhost(p.Origin.X + dx, p.Origin.Y + dy);
        Hover(p.Item, e.GetCurrentPoint(Timeline).Position);
    }

    private void OnCardReleased(object sender, PointerRoutedEventArgs e)
    {
        var p = _press;
        _press = null;
        if (p is null || !p.Moved)
        {
            return;
        }
        _justDragged = true;
        Hover(p.Item, e.GetCurrentPoint(Timeline).Position);
        var hot = _hot;
        Timeline.Probe = null;
        _hot = null;
        _lastMinutes = double.NaN;
        var vm = Vm;

        if (hot is { Fits: true })
        {
            var drop = new DropRequest(p.Item.JobId, hot.SegmentId);
            var origin = Timeline.TransformToVisual(GhostLayer).TransformPoint(new Point(0, 0));
            var x = origin.X + Timeline.XAt(hot.StartF);
            var width = Math.Max(Timeline.XAt(hot.EndF) - Timeline.XAt(hot.StartF), 24);
            var y = origin.Y + Timeline.LaneTop(Lane.Deck) + 5;
            Land(p, () => vm?.Drop.Execute(drop), x, y, width, 24);
            return;
        }

        if (hot is not null)
        {
            // Dropped on water it cannot use: the model says why in a toast.
            vm?.Drop.Execute(new DropRequest(p.Item.JobId, hot.SegmentId));
        }
        vm?.SettleCursor.Execute(null);
        Return(p);
    }

    private void OnCardLost(object sender, PointerRoutedEventArgs e)
    {
        // The Button releases its capture inside its own release handling, so capture-lost arrives before our
        // PointerReleased. Cancel on the next turn of the dispatcher, once a release in this dispatch has had its say.
        var p = _press;
        if (p is null)
        {
            return;
        }
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!ReferenceEquals(_press, p))
            {
                return;
            }
            _press = null;
            if (!p.Moved)
            {
                return;
            }
            Timeline.Probe = null;
            _hot = null;
            Vm?.SettleCursor.Execute(null);
            Return(p);
        });
    }

    // ------------------------------------------------------------ drag

    private void Lift(Press p)
    {
        StopFlight();
        GhostStation.Text = p.Item.Station;
        GhostTitle.Text = p.Item.Title;
        GhostChip.Text = $"{p.Item.Station} {p.Item.Title}";
        GhostCard.Visibility = Visibility.Visible;
        GhostChip.Visibility = Visibility.Collapsed;
        Ghost.Padding = new Thickness(12);
        Ghost.Width = p.Size.Width;
        Ghost.Height = p.Size.Height;
        GhostTurn.Angle = -1.2;
        Status(null);
        Ghost.Visibility = Visibility.Visible;
        p.Card.Opacity = 0.3;
        Timeline.Probe = new DragProbe(p.Item.Segments, "");
    }

    private void MoveGhost(double x, double y)
    {
        var move = GhostMove;
        move.X = x;
        move.Y = y;
    }

    /// <summary>Which segment is under the pointer, how the job fares there, and where the cursor should sit.</summary>
    private void Hover(QueueCard item, Point onTimeline)
    {
        var inside = onTimeline.X >= WaterTimeline.Gutter && onTimeline.X <= Timeline.ActualWidth - WaterTimeline.Gutter
                     && onTimeline.Y >= -24 && onTimeline.Y <= Timeline.ActualHeight + 24;
        if (!inside)
        {
            if (_hot is not null)
            {
                _hot = null;
                Timeline.Probe = new DragProbe(item.Segments, "");
                Status(null);
            }
            return;
        }
        var f = Timeline.FractionAt(onTimeline.X);
        var seg = item.Segments.FirstOrDefault(s => f >= s.Left && f < s.Left + s.Width) ?? item.Segments[^1];
        if (_hot?.SegmentId != seg.SegmentId)
        {
            _hot = seg;
            Timeline.Probe = new DragProbe(item.Segments, seg.SegmentId);
            Status(seg);
        }
        var minutes = seg.Fits ? seg.StartF * VoyageNight.SpanMinutes : Math.Round(f * VoyageNight.SpanMinutes / 5) * 5;
        if (minutes != _lastMinutes)
        {
            _lastMinutes = minutes;
            Vm?.MoveCursor.Execute(new CursorMove(minutes, Live: true, Snap: false));
        }
    }

    private void Status(SegmentFit? seg)
    {
        GhostIdle.Visibility = seg is null ? Visibility.Visible : Visibility.Collapsed;
        GhostFit.Visibility = seg is { Fits: true } ? Visibility.Visible : Visibility.Collapsed;
        GhostBlock.Visibility = seg is { Fits: false } ? Visibility.Visible : Visibility.Collapsed;
        GhostFitText.Text = seg?.GhostText ?? "";
        GhostBlockText.Text = seg?.GhostText ?? "";
    }

    /// <summary>The ghost turns into the chip it becomes and settles on the deck lane; the place happens when it lands.</summary>
    private void Land(Press p, Action place, double x, double y, double width, double height)
    {
        GhostCard.Visibility = Visibility.Collapsed;
        GhostChip.Visibility = Visibility.Visible;
        Ghost.Padding = new Thickness(8, 3, 8, 3);
        Fly(x, y, width, height, () =>
        {
            Ghost.Visibility = Visibility.Collapsed;
            p.Card.Opacity = 1;
            place();
        });
    }

    private void Return(Press p)
        => Fly(p.Origin.X, p.Origin.Y, p.Size.Width, p.Size.Height, () =>
        {
            Ghost.Visibility = Visibility.Collapsed;
            p.Card.Opacity = 1;
        });

    private void Fly(double x, double y, double width, double height, Action done)
    {
        StopFlight();
        if (Motion.Reduced)
        {
            done();
            return;
        }
        var move = GhostMove;
        var story = new Storyboard();
        Add(story, move, "X", x, false);
        Add(story, move, "Y", y, false);
        Add(story, GhostTurn, "Angle", 0, false);
        Add(story, Ghost, "Width", width, true);
        Add(story, Ghost, "Height", height, true);
        story.Completed += (_, _) =>
        {
            if (!ReferenceEquals(_flight, story))
            {
                return;
            }
            done();
            StopFlight();
        };
        _flight = story;
        story.Begin();
    }

    private static void Add(Storyboard story, DependencyObject target, string property, double to, bool dependent)
    {
        var frames = new DoubleAnimationUsingKeyFrames { EnableDependentAnimation = dependent };
        frames.KeyFrames.Add(new SplineDoubleKeyFrame
        {
            KeyTime = KeyTime.FromTimeSpan(Flight),
            Value = to,
            KeySpline = new KeySpline { ControlPoint1 = new Point(0.2, 0.8), ControlPoint2 = new Point(0.2, 1) },
        });
        Storyboard.SetTarget(frames, target);
        Storyboard.SetTargetProperty(frames, property);
        story.Children.Add(frames);
    }

    private void StopFlight()
    {
        var story = _flight;
        _flight = null;
        story?.Stop();
    }

    // ------------------------------------------------------------ inspector

    private void OnInspectorKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            Vm?.Close.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>Opening moves focus into the inspector; closing returns it to the card that opened it.</summary>
    private void OnInspectorToggled()
    {
        if (Inspector.Visibility == Visibility.Visible)
        {
            DispatcherQueue.TryEnqueue(() => InspectorClose.Focus(FocusState.Programmatic));
            return;
        }
        DispatcherQueue.TryEnqueue(() =>
        {
            var cards = Enumerable.Range(0, QueueList.Items.Count)
                .Select(i => QueueList.ContainerFromIndex(i))
                .Select(c => c is ContentPresenter cp && VisualTreeHelper.GetChildrenCount(cp) > 0 ? VisualTreeHelper.GetChild(cp, 0) as Button : null)
                .Where(b => b is not null)
                .ToList();
            var target = cards.FirstOrDefault(b => b!.Tag as string == _lastJob) ?? cards.FirstOrDefault();
            target?.Focus(FocusState.Programmatic);
        });
    }

    // ------------------------------------------------------------ helpers

    private bool Hook(UIElement element)
    {
        if (_hooked.TryGetValue(element, out _))
        {
            return false;
        }
        _hooked.Add(element, true);
        return true;
    }

    private static bool IsPrimary(PointerRoutedEventArgs e, UIElement relativeTo)
    {
        var point = e.GetCurrentPoint(relativeTo);
        return e.Pointer.PointerDeviceType != PointerDeviceType.Mouse || point.Properties.IsLeftButtonPressed;
    }

    private sealed class Press(Button card, QueueCard item, Point start, Point origin, Size size)
    {
        public Button Card { get; } = card;

        public QueueCard Item { get; } = item;

        public Point Start { get; } = start;

        public Point Origin { get; } = origin;

        public Size Size { get; } = size;

        public bool Moved { get; set; }
    }
}
