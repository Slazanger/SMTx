using SkiaSharp;

namespace SMTx.Map;

/// <summary>What part of the map is shown.</summary>
/// <param name="Centre">The place in the layout at the middle of the view.</param>
/// <param name="Scale">Device-independent pixels for each unit of the layout.</param>
public readonly record struct MapCamera(SKPoint Centre, float Scale)
{
    public SKPoint ToView(SKPoint place, SKSize view) =>
        new(((place.X - Centre.X) * Scale) + (view.Width / 2), ((place.Y - Centre.Y) * Scale) + (view.Height / 2));

    public SKPoint ToMap(SKPoint pixel, SKSize view) =>
        new(((pixel.X - (view.Width / 2)) / Scale) + Centre.X, ((pixel.Y - (view.Height / 2)) / Scale) + Centre.Y);

    /// <summary>The camera at another scale that keeps the map still under <paramref name="pixel"/>.</summary>
    public MapCamera ZoomedAround(SKPoint pixel, float scale, SKSize view)
    {
        var place = ToMap(pixel, view);
        return new MapCamera(new(place.X - ((pixel.X - (view.Width / 2)) / scale), place.Y - ((pixel.Y - (view.Height / 2)) / scale)), scale);
    }

    /// <summary>
    /// A step on the way to another camera. The centre follows the size of the view, so a zoom around the pointer keeps
    /// the map still under it for the whole animation.
    /// </summary>
    public static MapCamera Between(MapCamera from, MapCamera to, float part)
    {
        if (part >= 1)
        {
            return to;
        }

        float scale = from.Scale * MathF.Pow(to.Scale / from.Scale, part);
        float moved = MathF.Abs((to.Scale / from.Scale) - 1) < 0.001f ? part : ((1 / scale) - (1 / from.Scale)) / ((1 / to.Scale) - (1 / from.Scale));
        return new MapCamera(
            new(from.Centre.X + ((to.Centre.X - from.Centre.X) * moved), from.Centre.Y + ((to.Centre.Y - from.Centre.Y) * moved)), scale);
    }
}
