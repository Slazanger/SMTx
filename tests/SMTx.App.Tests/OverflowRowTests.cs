using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SMTx.App.Panels;

namespace SMTx.App.Tests;

public sealed class OverflowRowTests
{
    [AvaloniaFact]
    public void The_least_important_go_first_and_something_stands_in_for_them()
    {
        var (always, second, third, more) = (Box(100), Box(100), Box(100), Box(30));
        OverflowRow.SetRank(second, 1);
        OverflowRow.SetRank(third, 2);
        OverflowRow.SetInsteadOf(more, 2);
        var row = new OverflowRow { Spacing = 10, Children = { always, second, third, more } };

        Assert.Equal((true, true, true, false), At(320));
        Assert.Equal((true, true, false, true), At(319));
        Assert.Equal((true, false, false, true), At(200));
        Assert.Equal((true, true, true, false), At(320));

        // Too narrow even for the items that must stay, so the row wraps.
        Assert.Equal((true, false, false, true), At(110));
        Assert.Equal(20 + 4 + 20, row.DesiredSize.Height);
        Assert.Equal(new Point(0, 24), more.Bounds.Position);

        (bool, bool, bool, bool) At(double width)
        {
            row.Measure(new Size(width, 500));
            row.Arrange(new Rect(0, 0, width, row.DesiredSize.Height));
            return (always.IsVisible, second.IsVisible, third.IsVisible, more.IsVisible);
        }
    }

    [AvaloniaFact]
    public void One_can_take_what_is_left()
    {
        var (first, filling, last) = (Box(100), new Border { MinWidth = 40, Height = 20 }, Box(50));
        OverflowRow.SetFills(filling, true);
        var row = new OverflowRow { Spacing = 0, Children = { first, filling, last } };
        row.Measure(new Size(400, 500));
        row.Arrange(new Rect(0, 0, 400, 20));
        Assert.Equal((new Rect(100, 0, 250, 20), new Rect(350, 0, 50, 20)), (filling.Bounds, last.Bounds));
    }

    private static Border Box(double width) => new() { Width = width, Height = 20 };
}
