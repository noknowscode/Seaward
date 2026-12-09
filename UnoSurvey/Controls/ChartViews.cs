using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;

namespace UnoSurvey.Controls;

/// <summary>
/// Hosts a Skia chart under a paper curtain and pulls the curtain away when data first arrives.
/// Skia canvases ignore UIElement.Opacity, so a reveal is done by uncovering, not fading.
/// </summary>
public abstract partial class RevealHost : Grid
{
    private readonly UIElement _chart;
    private readonly Border _curtain;
    private readonly ScaleTransform _scale = new();
    private bool _revealed;

    protected RevealHost(UIElement chart, bool vertical)
    {
        Vertical = vertical;
        _chart = chart;
        // Hidden until its reveal starts: a canvas under a half-faded curtain would show through mid-entrance.
        chart.Visibility = Visibility.Collapsed;
        Children.Add(chart);
        _curtain = new Border
        {
            IsHitTestVisible = false,
            RenderTransformOrigin = vertical ? new Point(0.5, 1) : new Point(1, 0.5),
            RenderTransform = _scale,
        };
        PaintCurtain();
        Children.Add(_curtain);
        ActualThemeChanged += (_, _) => PaintCurtain();
    }

    // The curtain matches the sheet under it. A brush assigned from code does not follow {ThemeResource}, so it is
    // looked up again when the theme changes.
    private void PaintCurtain() => _curtain.Background = (Brush)Application.Current.Resources["SwSurfaceBrush"];

    private bool Vertical { get; }

    /// <summary>Wait before the first reveal, so it lands in the page's choreography.</summary>
    public TimeSpan RevealDelay { get; set; } = TimeSpan.FromMilliseconds(400);

    public TimeSpan RevealDuration { get; set; } = TimeSpan.FromMilliseconds(1100);

    protected void DataArrived()
    {
        if (_revealed)
        {
            return;
        }
        _revealed = true;
        Uncover(RevealDelay, RevealDuration);
    }

    /// <summary>Quick re-reveal, e.g. when the chart switches mode.</summary>
    protected void Replay()
    {
        if (_revealed)
        {
            Uncover(TimeSpan.Zero, TimeSpan.FromMilliseconds(620));
        }
    }

    private void Uncover(TimeSpan delay, TimeSpan duration)
    {
        if (Motion.Reduced)
        {
            _chart.Visibility = Visibility.Visible;
            _curtain.Visibility = Visibility.Collapsed;
            return;
        }
        _curtain.Visibility = Visibility.Visible;
        _scale.ScaleX = 1;
        _scale.ScaleY = 1;

        var show = new ObjectAnimationUsingKeyFrames { BeginTime = delay };
        show.KeyFrames.Add(new DiscreteObjectKeyFrame { KeyTime = TimeSpan.Zero, Value = Visibility.Visible });
        Storyboard.SetTarget(show, _chart);
        Storyboard.SetTargetProperty(show, "Visibility");

        // Single DoubleAnimation (not keyframes): keyframe animations on transforms left a stale render offset on Skia.
        var wipe = new DoubleAnimation
        {
            BeginTime = delay,
            From = 1,
            To = 0,
            Duration = duration,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        Storyboard.SetTarget(wipe, _scale);
        Storyboard.SetTargetProperty(wipe, Vertical ? "ScaleY" : "ScaleX");

        var sb = new Storyboard();
        sb.Children.Add(show);
        sb.Children.Add(wipe);
        sb.Completed += (_, _) =>
        {
            _chart.Visibility = Visibility.Visible;
            _curtain.Visibility = Visibility.Collapsed;
        };
        sb.Begin();
    }
}

/// <summary>Tide chart with a left-to-right draw-in.</summary>
public sealed partial class TideChartView : RevealHost
{
    private readonly TideChart _chart;

    public TideChartView() : this(new TideChart())
    {
    }

    private TideChartView(TideChart chart) : base(chart, vertical: false) => _chart = chart;

    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(nameof(Data), typeof(TideChartData), typeof(TideChartView),
            new PropertyMetadata(null, (d, e) => ((TideChartView)d).OnData(e.NewValue as TideChartData)));

    public TideChartData? Data
    {
        get => (TideChartData?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    private void OnData(TideChartData? data)
    {
        _chart.Data = data;
        if (data is not null)
        {
            DataArrived();
        }
    }
}

/// <summary>Section chart that sounds down from the surface on arrival and on each mode switch.</summary>
public sealed partial class SectionChartView : RevealHost
{
    private readonly SectionChart _chart;

    public SectionChartView() : this(new SectionChart())
    {
    }

    private SectionChartView(SectionChart chart) : base(chart, vertical: true) => _chart = chart;

    public static readonly DependencyProperty LineProperty =
        DependencyProperty.Register(nameof(Line), typeof(SurveyLine), typeof(SectionChartView),
            new PropertyMetadata(null, (d, e) => ((SectionChartView)d).OnLine(e.NewValue as SurveyLine)));

    public SurveyLine? Line
    {
        get => (SurveyLine?)GetValue(LineProperty);
        set => SetValue(LineProperty, value);
    }

    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.Register(nameof(Mode), typeof(int), typeof(SectionChartView),
            new PropertyMetadata(0, (d, e) => ((SectionChartView)d).OnMode((int)e.NewValue)));

    public int Mode
    {
        get => (int)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    private void OnLine(SurveyLine? line)
    {
        _chart.Line = line;
        if (line is not null)
        {
            DataArrived();
        }
    }

    private void OnMode(int mode)
    {
        _chart.Mode = mode;
        Replay();
    }
}
