using System.Windows;
using System.Windows.Controls;

namespace QMusic.Wpf.Controls;

public sealed class SquareDecorator : Decorator
{
    protected override Size MeasureOverride(Size constraint)
    {
        var width = double.IsNaN(constraint.Width) || double.IsInfinity(constraint.Width)
            ? 220d
            : constraint.Width;

        Child?.Measure(new Size(width, width));
        return new Size(width, width);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var side = double.IsNaN(arrangeSize.Width) || double.IsInfinity(arrangeSize.Width)
            ? 220d
            : arrangeSize.Width;

        Child?.Arrange(new Rect(0, 0, side, side));
        return new Size(side, side);
    }
}