using Windows.Foundation;

namespace UnoSurvey.Controls;

/// <summary>
/// Children in <see cref="Columns"/> equal columns, row by row. Given more height than the rows need, it spreads the
/// spare height between the rows (CSS align-content: space-between), so the Now panel's figures line up with the profile.
/// </summary>
public sealed partial class ColumnsPanel : Panel
{
    public int Columns { get; set; } = 2;

    public double ColumnSpacing { get; set; } = 16;

    public double RowSpacing { get; set; } = 12;

    private double ColumnWidth(double width) => Math.Max(0, (width - ColumnSpacing * (Columns - 1)) / Columns);

    protected override Size MeasureOverride(Size availableSize)
    {
        var cw = double.IsInfinity(availableSize.Width) ? double.PositiveInfinity : ColumnWidth(availableSize.Width);
        double height = 0, row = 0, widest = 0;
        for (var i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            child.Measure(new Size(cw, double.PositiveInfinity));
            row = Math.Max(row, child.DesiredSize.Height);
            widest = Math.Max(widest, child.DesiredSize.Width);
            if (i % Columns == Columns - 1 || i == Children.Count - 1)
            {
                height += row + (height > 0 ? RowSpacing : 0);
                row = 0;
            }
        }
        var width = double.IsInfinity(availableSize.Width) ? widest * Columns + ColumnSpacing * (Columns - 1) : availableSize.Width;
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var cw = ColumnWidth(finalSize.Width);
        var rows = (Children.Count + Columns - 1) / Columns;
        var heights = new double[rows];
        for (var i = 0; i < Children.Count; i++)
        {
            heights[i / Columns] = Math.Max(heights[i / Columns], Children[i].DesiredSize.Height);
        }
        var used = heights.Sum() + RowSpacing * Math.Max(0, rows - 1);
        var gap = RowSpacing + (rows > 1 ? Math.Max(0, finalSize.Height - used) / (rows - 1) : 0);
        double y = 0;
        for (var r = 0; r < rows; r++)
        {
            for (var c = 0; c < Columns && r * Columns + c < Children.Count; c++)
            {
                Children[r * Columns + c].Arrange(new Rect(c * (cw + ColumnSpacing), y, cw, heights[r]));
            }
            y += heights[r] + gap;
        }
        return finalSize;
    }
}
