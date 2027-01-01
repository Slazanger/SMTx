using Avalonia;
using SMTx.App.Overlay;

namespace SMTx.App.Tests.Overlay;

public sealed class OverlayPlaceTests
{
    private static readonly OverlayScreen Main = new(new PixelRect(0, 0, 1920, 1040), 1, true), Left = new(new PixelRect(-2560, 0, 2560, 1440), 1.25, false);

    [Fact]
    public void A_new_overlay_is_at_the_top_right_and_does_not_cover_the_one_before()
    {
        var first = OverlayPlace.Fit(new SavedOverlay(), [Left, Main])!.Value;
        var second = OverlayPlace.Fit(new SavedOverlay(), [Left, Main], others: 1)!.Value;

        Assert.Equal((new PixelPoint(1920 - 600 - 24, 24), new Size(600, 600)), first);
        Assert.NotEqual(first.Position, second.Position);
    }

    [Fact]
    public void It_stays_where_the_player_put_it_even_partly_off_the_screen()
    {
        Assert.Equal(new PixelPoint(-2000, 100), OverlayPlace.Fit(new SavedOverlay(-2000, 100), [Left, Main])!.Value.Position);
        Assert.Equal(new PixelPoint(1700, 900), OverlayPlace.Fit(new SavedOverlay(1700, 900), [Left, Main])!.Value.Position);
    }

    [Theory]
    [InlineData(-2000, 100)] // the left screen is no longer there
    [InlineData(5000, 9000)]
    [InlineData(1900, 100)] // too little of it is visible to drag
    [InlineData(300, -500)] // its bar is above the screen
    [InlineData(int.MinValue, int.MaxValue)]
    public void It_comes_to_the_nearest_screen_if_its_own_is_gone(int x, int y)
    {
        var (position, size) = OverlayPlace.Fit(new SavedOverlay(x, y), [Main])!.Value;
        Assert.True(Main.Area.Contains(new PixelRect(position, PixelSize.FromSize(size, 1))), $"{position}");
    }

    [Fact]
    public void It_fits_a_smaller_screen_and_nonsense_becomes_sense()
    {
        var small = new OverlayScreen(new PixelRect(0, 0, 800, 600), 2, true);
        Assert.Equal(new Size(400, 300), OverlayPlace.Fit(new SavedOverlay(0, 0), [small])!.Value.Size);
        Assert.Equal(new Size(SavedOverlay.SmallestWidth, SavedOverlay.DefaultSize), OverlayPlace.Fit(new SavedOverlay(0, 0, -5, double.NaN), [Main])!.Value.Size);
        Assert.Null(OverlayPlace.Fit(new SavedOverlay(), []));
    }
}
