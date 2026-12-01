using Microsoft.UI.Xaml.Media.Animation;

namespace UnoSurvey.Controls;

/// <summary>Two-way segmented switch. The paper thumb slides under the chosen label with a small overshoot.</summary>
public sealed partial class Segmented : UserControl
{
    private static int _groups;
    private Storyboard? _slide;

    public Segmented()
    {
        InitializeComponent();
        var group = $"seg{++_groups}";
        First.GroupName = group;
        Second.GroupName = group;
        SizeChanged += (_, _) => Place(animate: false);
        Loaded += (_, _) => Sync();
    }

    public static readonly DependencyProperty SelectedIndexProperty =
        DependencyProperty.Register(nameof(SelectedIndex), typeof(int), typeof(Segmented),
            new PropertyMetadata(0, (d, _) => ((Segmented)d).Sync()));

    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    public static readonly DependencyProperty FirstLabelProperty =
        DependencyProperty.Register(nameof(FirstLabel), typeof(string), typeof(Segmented),
            new PropertyMetadata("", (d, e) => ((Segmented)d).First.Content = e.NewValue));

    public string FirstLabel
    {
        get => (string)GetValue(FirstLabelProperty);
        set => SetValue(FirstLabelProperty, value);
    }

    public static readonly DependencyProperty SecondLabelProperty =
        DependencyProperty.Register(nameof(SecondLabel), typeof(string), typeof(Segmented),
            new PropertyMetadata("", (d, e) => ((Segmented)d).Second.Content = e.NewValue));

    public string SecondLabel
    {
        get => (string)GetValue(SecondLabelProperty);
        set => SetValue(SecondLabelProperty, value);
    }

    private void Sync()
    {
        First.IsChecked = SelectedIndex == 0;
        Second.IsChecked = SelectedIndex == 1;
        Place(animate: IsLoaded && !Motion.Reduced);
    }

    private void OnChecked(object sender, RoutedEventArgs e)
    {
        var index = ReferenceEquals(sender, Second) ? 1 : 0;
        if (SelectedIndex != index)
        {
            SelectedIndex = index;
        }
    }

    private void Place(bool animate)
    {
        var width = (Root.ActualWidth - Root.Padding.Left - Root.Padding.Right) / 2;
        if (width <= 0)
        {
            return;
        }
        Thumb.Width = width;
        Thumb.HorizontalAlignment = HorizontalAlignment.Left;
        Grid.SetColumnSpan(Thumb, 2);
        var x = SelectedIndex * width;
        var current = ThumbShift.X;
        _slide?.Stop();
        ThumbShift.X = current;
        if (!animate)
        {
            ThumbShift.X = x;
            return;
        }
        var anim = new DoubleAnimation
        {
            To = x,
            Duration = TimeSpan.FromMilliseconds(520),
            EasingFunction = new BackEase { Amplitude = 0.3, EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(anim, ThumbShift);
        Storyboard.SetTargetProperty(anim, "X");
        _slide = new Storyboard();
        _slide.Children.Add(anim);
        _slide.Begin();
    }
}
