using SkiaSharp;
using SMTx.App.Panels;

namespace SMTx.App;

/// <summary>The app's icon: its map symbol on a dark disc, which is visible on both light and dark bars.</summary>
public static class AppPicture
{
    /// <summary>As a PNG file.</summary>
    /// <param name="size">Width and height in pixels.</param>
    public static byte[] Draw(int size)
    {
        using var surface = SKSurface.Create(new SKImageInfo(size, size));
        var canvas = surface.Canvas;
        using var disc = new SKPaint { Color = new SKColor(0x16, 0x20, 0x2C), IsAntialias = true };
        using var ink = new SKPaint { Color = new SKColor(0x5A, 0xC8, 0xFA), IsAntialias = true };
        using var symbol = SKPath.ParseSvgPathData(Icons.Map);
        canvas.DrawCircle(size / 2f, size / 2f, size / 2f, disc);
        canvas.Translate(size / 2f, size / 2f);
        canvas.Scale(size * 0.68f / 24);
        canvas.Translate(-symbol.Bounds.MidX, -symbol.Bounds.MidY);
        canvas.DrawPath(symbol, ink);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
