using SkiaSharp;

namespace SMTx.Desktop.Tests;

public sealed class NativeLibraryTests
{
    // SkiaSharp refuses a native library of another version, and only at run time. It has gone wrong on Linux alone,
    // because the native library for each system is a separate package.
    [Fact]
    public void Skia_loads_with_the_packages_the_app_ships()
    {
        using var surface = SKSurface.Create(new SKImageInfo(4, 4));
        surface.Canvas.Clear(SKColors.Red);
        using var image = surface.Snapshot();
        using var pixels = image.PeekPixels();

        Assert.Equal(SKColors.Red, pixels.GetPixelColor(1, 1));
    }
}
