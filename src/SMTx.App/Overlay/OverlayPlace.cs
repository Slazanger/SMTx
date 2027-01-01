using Avalonia;

namespace SMTx.App.Overlay;

/// <param name="Area">The area without the taskbar, in pixels of the whole desktop.</param>
public readonly record struct OverlayScreen(PixelRect Area, double Scaling, bool IsPrimary);

/// <summary>Finds a position for an overlay on the currently connected screens.</summary>
public static class OverlayPlace
{
    private const int Gap = 24, Step = 32;

    // The player drags the overlay by the bar at the top, so enough of the bar has to be on a screen.
    private const int Bar = 28, Handle = 80;

    /// <param name="others">How many overlays are already open, so that a new one does not cover them exactly.</param>
    /// <returns>The position in pixels and the size in device-independent pixels. Null if there are no screens, in which case the system decides.</returns>
    public static (PixelPoint Position, Size Size)? Fit(SavedOverlay saved, IReadOnlyList<OverlayScreen> screens, int others = 0)
    {
        if (screens.Count == 0)
        {
            return null;
        }

        double width = Sane(saved.Width, SavedOverlay.SmallestWidth), height = Sane(saved.Height, SavedOverlay.SmallestHeight);
        if (saved is not { X: { } x, Y: { } y })
        {
            var usual = screens.FirstOrDefault(screen => screen.IsPrimary, screens[0]);
            var (free, pixels) = Shrink(usual);
            int away = others * Step;
            return (Inside(new PixelPoint(usual.Area.Right - pixels.Width - Gap - away, usual.Area.Y + Gap + away), pixels, usual.Area), free);
        }

        var wanted = new PixelPoint(x, y);
        foreach (var screen in screens)
        {
            var (free, pixels) = Shrink(screen);
            var bar = screen.Area.Intersect(new PixelRect(wanted, new PixelSize(pixels.Width, (int)(Bar * screen.Scaling))));
            if (bar.Width >= Math.Min(Handle * screen.Scaling, pixels.Width) && bar.Height >= Bar * screen.Scaling / 2)
            {
                return (wanted, free);
            }
        }

        // The overlay's screen is gone. The player probably expects it on the nearest one.
        var nearest = screens.MinBy(screen => DistanceTo(screen.Area, wanted));
        var (size, all) = Shrink(nearest);
        return (Inside(wanted, all, nearest.Area), size);

        (Size Size, PixelSize Pixels) Shrink(OverlayScreen screen)
        {
            var size = new Size(Math.Min(width, screen.Area.Width / screen.Scaling), Math.Min(height, screen.Area.Height / screen.Scaling));
            return (size, PixelSize.FromSize(size, screen.Scaling));
        }
    }

    private static double Sane(double value, double smallest) => double.IsFinite(value) ? Math.Clamp(value, smallest, 10_000) : SavedOverlay.DefaultSize;

    private static PixelPoint Inside(PixelPoint wanted, PixelSize size, PixelRect area) => new(
        Math.Clamp(wanted.X, area.X, Math.Max(area.X, area.Right - size.Width)), Math.Clamp(wanted.Y, area.Y, Math.Max(area.Y, area.Bottom - size.Height)));

    private static double DistanceTo(PixelRect area, PixelPoint point)
    {
        double x = point.X - Math.Clamp((double)point.X, area.X, area.Right), y = point.Y - Math.Clamp((double)point.Y, area.Y, area.Bottom);
        return (x * x) + (y * y);
    }
}
