using Windows.Foundation;
namespace UnoSurvey.Controls;

/// <summary>Lays children left to right and wraps to a new line when the row is full (legends).</summary>
public sealed partial class FlowPanel : Panel
{
    public double HorizontalSpacing { get; set; } = 18;

    public double VerticalSpacing { get; set; } = 6;

    protected override Size MeasureOverride(Size availableSize)
    {
        double x = 0, y = 0, row = 0, widest = 0;
        foreach (var child in Children)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = child.DesiredSize;
            if (x > 0 && x + size.Width > availableSize.Width)
            {
                y += row + VerticalSpacing;
                x = 0;
                row = 0;
            }
            x += size.Width + HorizontalSpacing;
            widest = Math.Max(widest, x - HorizontalSpacing);
            row = Math.Max(row, size.Height);
        }
        return new Size(double.IsInfinity(availableSize.Width) ? widest : availableSize.Width, y + row);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double x = 0, y = 0, row = 0;
        foreach (var child in Children)
        {
            var size = child.DesiredSize;
            if (x > 0 && x + size.Width > finalSize.Width)
            {
                y += row + VerticalSpacing;
                x = 0;
                row = 0;
            }
            child.Arrange(new Rect(x, y, size.Width, size.Height));
            x += size.Width + HorizontalSpacing;
            row = Math.Max(row, size.Height);
        }
        return finalSize;
    }
}
