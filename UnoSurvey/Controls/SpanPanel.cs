using Windows.Foundation;

namespace UnoSurvey.Controls;

/// <summary>
/// Places children at a fraction of its width, as the prototype's percentage-positioned marks do. A child with a Span
/// fraction spans [Left, Left + Width]; a child without one keeps its own width and is centred on Left. Each child gets the
/// panel's full height and aligns inside it. In an ItemsControl, set the attached values on the item template's root: the
/// panel reads them through the item container.
/// </summary>
public sealed partial class SpanPanel : Panel
{
    public static readonly DependencyProperty LeftProperty = DependencyProperty.RegisterAttached(
        "Left", typeof(double), typeof(SpanPanel), new PropertyMetadata(0d, OnPlacementChanged));

    public static readonly DependencyProperty SpanProperty = DependencyProperty.RegisterAttached(
        "Span", typeof(double), typeof(SpanPanel), new PropertyMetadata(-1d, OnPlacementChanged));

    public static double GetLeft(DependencyObject o) => (double)o.GetValue(LeftProperty);

    public static void SetLeft(DependencyObject o, double value) => o.SetValue(LeftProperty, value);

    public static double GetSpan(DependencyObject o) => (double)o.GetValue(SpanProperty);

    public static void SetSpan(DependencyObject o, double value) => o.SetValue(SpanProperty, value);

    private static void OnPlacementChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        // The element is a direct child, or the template root inside an ItemsControl's container.
        var parent = VisualTreeHelper.GetParent(d);
        if (parent is not SpanPanel && parent is not null)
        {
            parent = VisualTreeHelper.GetParent(parent);
        }
        (parent as SpanPanel)?.InvalidateArrange();
    }

    private static DependencyObject Source(UIElement child)
    {
        if (child is ContentPresenter && child.ReadLocalValue(LeftProperty) == DependencyProperty.UnsetValue
            && VisualTreeHelper.GetChildrenCount(child) > 0)
        {
            return VisualTreeHelper.GetChild(child, 0);
        }
        return child;
    }

    private static (double Left, double Width) Placement(UIElement child)
    {
        var source = Source(child);
        return (GetLeft(source), GetSpan(source));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        var height = 0d;
        foreach (var child in Children)
        {
            var (_, w) = Placement(child);
            child.Measure(new Size(w >= 0 && width > 0 ? w * width : double.PositiveInfinity, availableSize.Height));
            height = Math.Max(height, child.DesiredSize.Height);
        }
        return new Size(width, double.IsInfinity(availableSize.Height) ? height : Math.Min(height, availableSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var child in Children)
        {
            var (left, w) = Placement(child);
            var x = left * finalSize.Width;
            var width = w >= 0 ? w * finalSize.Width : child.DesiredSize.Width;
            if (w < 0)
            {
                x -= width / 2;
            }
            child.Arrange(new Rect(x, 0, Math.Max(0, width), finalSize.Height));
        }
        return finalSize;
    }
}

