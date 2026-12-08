using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;

namespace UnoSurvey.Controls;

/// <summary>
/// Live heading tape. The strip is drawn once; heading changes move it with a TranslateTransform storyboard:
/// a damped settle on the first reading, then a 900 ms sine glide per reading.
/// State changes run on a timer, not on Storyboard.Completed, so a tape that is collapsed mid-settle still catches up.
/// </summary>
public sealed partial class CompassTape : UserControl
{
    private static readonly TimeSpan SettleLength = TimeSpan.FromMilliseconds(1500);

    private Storyboard? _running;
    private DispatcherQueueTimer? _settleTimer;
    private bool _settled;
    private bool _settling;
    private double _display = double.NaN;
    private double? _pending;
    private bool _startQueued;

    public CompassTape()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Layout(e.NewSize);
        // Motion is app-wide (static): subscribe only while in the tree, so the static event never pins this tape.
        Loaded += (_, _) =>
        {
            Motion.Changed -= OnMotionChanged;
            Motion.Changed += OnMotionChanged;
        };
        Unloaded += (_, _) =>
        {
            Motion.Changed -= OnMotionChanged;
            _running?.Stop();
            _settleTimer?.Stop();
        };
    }

    // xaml-lint: allow codebehind - custom control internals: the tape follows the app-wide motion preference
    private void OnMotionChanged(object? sender, EventArgs e)
    {
        if (Motion.Reduced && HasReading)
        {
            JumpTo(Heading);
        }
    }

    public static readonly DependencyProperty HeadingProperty =
        DependencyProperty.Register(nameof(Heading), typeof(double), typeof(CompassTape),
            new PropertyMetadata(double.NaN, (d, _) => ((CompassTape)d).OnReading()));

    /// <summary>Gyro heading, degrees true.</summary>
    public double Heading
    {
        get => (double)GetValue(HeadingProperty);
        set => SetValue(HeadingProperty, value);
    }

    public static readonly DependencyProperty CourseToSteerProperty =
        DependencyProperty.Register(nameof(CourseToSteer), typeof(double), typeof(CompassTape),
            new PropertyMetadata(63.0, (d, _) => ((CompassTape)d).OnCourse()));

    public double CourseToSteer
    {
        get => (double)GetValue(CourseToSteerProperty);
        set => SetValue(CourseToSteerProperty, value);
    }

    public static readonly DependencyProperty HasReadingProperty =
        DependencyProperty.Register(nameof(HasReading), typeof(bool), typeof(CompassTape),
            new PropertyMetadata(false, (d, _) => ((CompassTape)d).OnReading()));

    /// <summary>False until the first gyro reading arrives (the bound heading reads 0 before then).</summary>
    public bool HasReading
    {
        get => (bool)GetValue(HasReadingProperty);
        set => SetValue(HasReadingProperty, value);
    }

    private void OnCourse()
    {
        if (CourseToSteer > 0 && Strip.CourseToSteer != CourseToSteer)
        {
            Strip.CourseToSteer = CourseToSteer;
            Strip.Build();
        }
    }

    public static readonly DependencyProperty PixelsPerDegreeProperty =
        DependencyProperty.Register(nameof(PixelsPerDegree), typeof(double), typeof(CompassTape),
            new PropertyMetadata(8.0, (d, _) => ((CompassTape)d).Layout(((CompassTape)d).RenderSize)));

    public double PixelsPerDegree
    {
        get => (double)GetValue(PixelsPerDegreeProperty);
        set => SetValue(PixelsPerDegreeProperty, value);
    }

    /// <summary>Delay before the first settle, to sit inside the page's entrance choreography.</summary>
    public TimeSpan SettleDelay { get; set; } = TimeSpan.FromMilliseconds(250);

    private void Layout(Size size)
    {
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }
        Root.Clip = new RectangleGeometry { Rect = new Rect(0, 0, size.Width, size.Height) };
        Strip.Configure(PixelsPerDegree, size.Height);

        // Lubber: head just above the card's major ticks, line down to the base.
        var compact = PixelsPerDegree < 7;
        var baseGap = compact ? 8 : 9;
        var major = compact ? 12 : 14;
        LubberLine.Margin = new Thickness(0, 0, 0, baseGap);
        LubberLine.Height = major + 3;
        LubberHead.Margin = new Thickness(0, 0, 0, baseGap + major + 1);
        CenterGap.Margin = new Thickness(0, 0, 0, baseGap + major + 1);

        if (!double.IsNaN(_display))
        {
            _running?.Stop();
            Shift.X = OffsetFor(_display);
        }
        else
        {
            OnReading();
        }
    }

    private double OffsetFor(double degrees) => RenderSize.Width / 2 - Strip.XOf(degrees);

    private void OnReading()
    {
        var heading = Heading;
        if (!HasReading || double.IsNaN(heading))
        {
            return;
        }
        if (RenderSize.Width <= 0)
        {
            // Not laid out yet: Layout() places the card once the size is known.
            return;
        }
        if (Motion.Reduced)
        {
            JumpTo(heading);
            return;
        }
        if (_settled)
        {
            Glide(heading);
        }
        else if (_settling)
        {
            _pending = heading;
        }
        else if (!_startQueued)
        {
            // Nav.* bindings update one after another; start once they have all landed.
            _startQueued = true;
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                _startQueued = false;
                if (!_settled && !_settling && !double.IsNaN(Heading))
                {
                    Settle(Heading);
                }
            });
        }
    }

    private void JumpTo(double heading)
    {
        _running?.Stop();
        _settleTimer?.Stop();
        _display = Normalise(heading);
        Shift.X = OffsetFor(_display);
        _settled = true;
        _settling = false;
        _pending = null;
    }

    private void Settle(double heading)
    {
        _settling = true;
        _display = Normalise(heading);
        var target = OffsetFor(_display);
        var px = PixelsPerDegree;
        // Swing in from 52° off and damp out like a card settling in its bowl.
        Shift.X = target + 52 * px;
        Run(new DoubleAnimation
        {
            BeginTime = SettleDelay,
            From = target + 52 * px,
            To = target,
            Duration = SettleLength,
            EasingFunction = new ElasticEase { EasingMode = EasingMode.EaseOut, Oscillations = 2, Springiness = 5 },
        });

        _settleTimer ??= DispatcherQueue.CreateTimer();
        _settleTimer.Stop();
        _settleTimer.IsRepeating = false;
        _settleTimer.Interval = SettleDelay + SettleLength + TimeSpan.FromMilliseconds(30);
        _settleTimer.Tick += OnSettled;
        _settleTimer.Start();
    }

    private void OnSettled(DispatcherQueueTimer sender, object args)
    {
        sender.Tick -= OnSettled;
        _settling = false;
        _settled = true;
        if (_pending is { } p)
        {
            _pending = null;
            Glide(p);
        }
    }

    private void Glide(double heading)
    {
        var current = double.IsNaN(_display) ? heading : _display;
        if (current is < -90 or > 450)
        {
            // Re-centre on the strip; the card repeats every 360°, so the jump is invisible.
            _running?.Stop();
            current = Normalise(current);
            Shift.X = OffsetFor(current);
        }
        _display = current + Angle.Delta(heading, current);
        Run(new DoubleAnimation
        {
            To = OffsetFor(_display),
            Duration = TimeSpan.FromMilliseconds(900),
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        });
    }

    private void Run(Timeline anim)
    {
        // Stopping a storyboard drops back to the local value: pin the animated value first so the next glide starts where the card is.
        var current = Shift.X;
        _running?.Stop();
        Shift.X = current;
        var sb = new Storyboard { FillBehavior = FillBehavior.HoldEnd };
        Storyboard.SetTarget(anim, Shift);
        Storyboard.SetTargetProperty(anim, "X");
        sb.Children.Add(anim);
        _running = sb;
        sb.Begin();
    }

    private static double Normalise(double d) => ((d % 360) + 360) % 360;
}
