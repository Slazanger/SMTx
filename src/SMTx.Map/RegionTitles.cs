using SkiaSharp;
using SMTx.Core;

namespace SMTx.Map;

/// <summary>
/// The names of regions, large and faint behind the systems, once the map is zoomed in too far for <see cref="MapGeometry.RegionNames"/>.
/// They belong to the map just as the systems do: each keeps its place among them, and grows with the zoom. Maps of one region or warzone have none.
/// </summary>
internal sealed class RegionTitles : IDisposable
{
    public const float Strength = 0.06f;

    // Text size, in multiples of the distance between neighbouring systems. Regions that are too narrow for the largest size have smaller names.
    private const float Largest = 3.2f, Smallest = 1.4f;

    // The font size used to create the pictures, which are scaled when drawn.
    private const float FontSize = 100;

    private readonly SKPaint _paint = new() { IsAntialias = true };
    private MapGeometry? _geometry;
    private Title[] _titles = [];
    private (SKTextBlob Text, float Baseline)[] _pictures = [];

    /// <param name="Box">The name's position on the map, in layout units.</param>
    /// <param name="Size">Text size, in the same units.</param>
    public sealed record Title(string Text, SKRect Box, float Size);

    /// <summary>How strong the names are at this zoom, from 0 to 1. They appear where the names on the whole map end.</summary>
    public static float StrengthAt(MapFrame frame)
    {
        var geometry = frame.Geometry;
        if (!geometry.Options.RegionNames || !geometry.Scene.Part.IsWhole || frame.IsSeeThrough)
        {
            return 0;
        }

        float start = DetailLevels.StartOf(DetailLevel.WideRegion, geometry.Layout) * MapGeometry.RegionNamesUntil;
        return Math.Clamp(((frame.Camera.Scale / start) - 1) / 0.08f, 0, 1);
    }

    /// <summary>
    /// Puts each name in the middle of its region, as large as the region's width allows. Where two would overlap, the smaller region's name moves or shrinks.
    /// </summary>
    public static Title[] Find(MapGeometry geometry)
    {
        var (scene, layout, text) = (geometry.Scene, geometry.Layout, geometry.Text);
        var titles = new List<Title>();
        foreach (var region in Enumerable.Range(0, scene.Systems.Length).GroupBy(i => scene.Systems[i].Region).OrderByDescending(region => region.Count()))
        {
            if (scene.Data[region.Key].Name is not { English.Length: > 0 } names)
            {
                continue;
            }

            string name = names.In(text.Language);
            var middle = geometry.Middle([.. region]);
            using var font = CreateFont(text, name);
            float width = font.MeasureText(name) / FontSize;
            float size = Math.Clamp(MapLayout.BoundsOf(region.Select(i => layout.Points[i])).Width / width, Smallest * layout.Spacing, Largest * layout.Spacing);
            titles.Add(Fit(name, middle, width, size));
        }

        return [.. titles];

        Title Fit(string name, SKPoint middle, float width, float size)
        {
            foreach (float part in new[] { 1, 0.8f, 0.6f })
            {
                foreach (float lines in new[] { 0, -0.7f, 0.7f, -1.4f, 1.4f })
                {
                    var box = Box(size * part, lines);
                    if (!titles.Any(other => other.Box.IntersectsWith(box)))
                    {
                        return new(name, box, size * part);
                    }
                }
            }

            return new(name, Box(size * 0.6f, 0), size * 0.6f);

            SKRect Box(float size, float lines) => SKRect.Create(middle.X - (width * size / 2), middle.Y + ((lines - 0.5f) * size), width * size, size);
        }
    }

    /// <summary>Draws on a canvas whose origin is the origin of the layout, in physical pixels.</summary>
    public void Draw(SKCanvas canvas, MapFrame frame, SKSize view)
    {
        float strength = StrengthAt(frame);
        if (strength <= 0)
        {
            return;
        }

        if (_geometry != frame.Geometry)
        {
            DisposePictures();
            _titles = Find(frame.Geometry);
            _pictures = [.. _titles.Select(title => Picture(frame.Geometry.Text, title.Text))];
            _geometry = frame.Geometry;
        }

        var (centre, scale) = (frame.Camera.Centre, frame.Camera.Scale);
        var shown = SKRect.Create(centre.X - (view.Width / 2 / scale), centre.Y - (view.Height / 2 / scale), view.Width / scale, view.Height / scale);
        _paint.Color = frame.Theme.RegionName.WithAlpha((byte)MathF.Round(255 * Strength * strength));
        scale *= frame.PixelScale;
        for (int i = 0; i < _titles.Length; i++)
        {
            var title = _titles[i];
            if (!title.Box.IntersectsWith(shown))
            {
                continue;
            }

            canvas.Save();
            canvas.Translate(title.Box.Left * scale, title.Box.MidY * scale);
            canvas.Scale(title.Size * scale / FontSize);
            canvas.DrawText(_pictures[i].Text, 0, _pictures[i].Baseline, _paint);
            canvas.Restore();
        }
    }

    public void Dispose()
    {
        DisposePictures();
        _paint.Dispose();
    }

    private static (SKTextBlob Text, float Baseline) Picture(MapText text, string name)
    {
        using var font = CreateFont(text, name);

        // Centred on the capitals.
        float capitals = font.Metrics.CapHeight;
        return (SKTextBlob.Create(name, font)!, (capitals > 0 ? capitals : FontSize * 0.7f) / 2);
    }

    /// <summary>The same size whatever text size the player has chosen, because the names scale with the map.</summary>
    private static SKFont CreateFont(MapText text, string name)
    {
        var font = text.CreateFont(TextStyle.RegionName, name, 1);
        font.Size = FontSize;
        return font;
    }

    private void DisposePictures()
    {
        foreach (var (text, _) in _pictures)
        {
            text.Dispose();
        }

        (_pictures, _titles, _geometry) = ([], [], null);
    }
}
