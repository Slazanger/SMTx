using System.Diagnostics;
using SkiaSharp;

namespace SMTx.Map;

/// <summary>How much processor time the last frame took, in milliseconds.</summary>
/// <param name="Prepare">Creating the atlas and items. Only after a change of layout, theme or text.</param>
/// <param name="Rebuild">Adjusting the meshes to a new scale.</param>
public readonly record struct FrameTimes(double Prepare, double Rebuild, double Draw);

/// <summary>Draws the map with Skia. Belongs to one map view, and is only used from the render thread.</summary>
public sealed class MapRenderer : IDisposable
{
    // The first layer's background is beneath that of the others, and the same goes for the marks.
    private readonly MapLayer[] _layers =
    [
        new BackgroundLayer(), new ConstellationLayer(), new GateLayer(), new DangerLayer(), new ReachLayer(), new BridgeLayer(), new RouteLayer(), new CardLayer(), new ValueLayer(), new IconLayer(), new BookmarkLayer(), new NameLayer(),
        new CharacterLayer(), new KillLayer(), new IntelLayer(),
    ];

    private readonly SKPaint _atlasPaint = new(), _plainPaint = new() { Color = SKColors.White };
    private readonly SKPaint _ring = new() { IsAntialias = true, Style = SKPaintStyle.Stroke };
    private readonly RegionTitles _regionTitles = new();
    private SpriteAtlas? _atlas;
    private GRContext? _gpu;
    private MapFrame? _last;

    public FrameTimes LastTimes { get; private set; }

    internal IReadOnlyList<MapLayer> Layers => _layers;

    /// <summary>Draws onto the whole canvas, whose matrix must be in physical pixels.</summary>
    /// <param name="view">The size of the view in device-independent pixels.</param>
    public void Draw(SKCanvas canvas, GRContext? gpu, MapFrame frame, SKSize view)
    {
        long start = Stopwatch.GetTimestamp();
        var (geometry, camera, pixel) = (frame.Geometry, frame.Camera, frame.PixelScale);
        bool newAtlas = _atlas is null || _last is null || gpu != _gpu
            || frame.Geometries != _last.Geometries || frame.Theme != _last.Theme || pixel != _last.PixelScale;
        if (newAtlas)
        {
            _atlas?.Dispose();
            _atlas = SpriteAtlas.Create(frame.Geometries, frame.Theme, pixel);
            _atlasPaint.Shader = _atlas.CreateShader(gpu);
            _gpu = gpu;
        }

        long prepared = Stopwatch.GetTimestamp();
        foreach (var layer in _layers)
        {
            layer.Update(frame, _atlas!, newAtlas);
        }

        _last = frame;
        long rebuilt = Stopwatch.GetTimestamp();

        // Whole pixels when not moving, so that names stay sharp wherever the map is dragged to.
        float x = ((view.Width / 2) - (camera.Centre.X * camera.Scale)) * pixel, y = ((view.Height / 2) - (camera.Centre.Y * camera.Scale)) * pixel;
        if (!frame.IsSeeThrough)
        {
            canvas.Clear(frame.Theme.Background);
        }

        canvas.Save();
        canvas.Translate(frame.Zooming ? x : MathF.Round(x), frame.Zooming ? y : MathF.Round(y));
        foreach (var layer in _layers)
        {
            layer.DrawBackground(canvas, _atlasPaint, _plainPaint);
            if (layer is BackgroundLayer)
            {
                _regionTitles.Draw(canvas, frame, view);
            }
        }

        foreach (var layer in _layers)
        {
            layer.DrawMotion(canvas, frame);
        }

        foreach (var layer in _layers)
        {
            layer.DrawUnderNames(canvas, _atlasPaint);
        }

        foreach (var layer in _layers)
        {
            layer.Draw(canvas, _atlasPaint, _plainPaint);
        }

        DrawGatesOf(canvas, frame, frame.Hovered);
        DrawRing(canvas, frame, frame.Hovered, frame.Theme.Hover, 1);
        DrawRing(canvas, frame, frame.Selected, frame.Theme.Selection, 2);
        canvas.Restore();
        LastTimes = new FrameTimes(Ms(start, prepared), Ms(prepared, rebuilt), Ms(rebuilt, Stopwatch.GetTimestamp()));

        static double Ms(long from, long to) => Stopwatch.GetElapsedTime(from, to).TotalMilliseconds;
    }

    public void Dispose()
    {
        foreach (var layer in _layers)
        {
            layer.Dispose();
        }

        _regionTitles.Dispose();
        _atlas?.Dispose();
        _atlasPaint.Dispose();
        _plainPaint.Dispose();
        _ring.Dispose();
    }

    /// <summary>The gates of the system under the pointer. The lines start at the edge of its box, so that nothing is drawn over its value.</summary>
    private void DrawGatesOf(SKCanvas canvas, MapFrame frame, int system)
    {
        if (system < 0)
        {
            return;
        }

        float scale = frame.Camera.Scale, pixel = frame.PixelScale;
        _ring.Color = frame.Theme.Hover;
        _ring.StrokeWidth = 1.5f * pixel;
        foreach (var gate in frame.Geometry.Scene.Gates)
        {
            if (gate.A != system && gate.B != system)
            {
                continue;
            }

            SKPoint a = Pixel(gate.A), b = Pixel(gate.B), along = b - a;
            float length = along.Length, from = Inset(gate.A), to = Inset(gate.B);
            if (length > from + to)
            {
                along = new SKPoint(along.X / length, along.Y / length);
                canvas.DrawLine(a.X + (along.X * from), a.Y + (along.Y * from), b.X - (along.X * to), b.Y - (along.Y * to), _ring);
            }

            // How much of the line is inside the box when it leaves in this direction.
            float Inset(int end)
            {
                var box = frame.Geometry.BodyAt(end, scale);
                if (frame.Geometry.IsRoundAt(end, scale))
                {
                    return box.Width / 2 * pixel;
                }

                float x = Math.Abs(along.X) < 0.01f ? float.MaxValue : box.Width / 2 * pixel * length / Math.Abs(along.X);
                float y = Math.Abs(along.Y) < 0.01f ? float.MaxValue : box.Height / 2 * pixel * length / Math.Abs(along.Y);
                return Math.Min(x, y);
            }
        }

        SKPoint Pixel(int i)
        {
            var place = frame.Geometry.Layout.Points[i];
            return new(place.X * scale * pixel, place.Y * scale * pixel);
        }
    }

    // At most one or two systems, so these are drawn directly.
    private void DrawRing(SKCanvas canvas, MapFrame frame, int system, SKColor colour, float width)
    {
        if (system < 0)
        {
            return;
        }

        float pixel = frame.PixelScale, scale = frame.Camera.Scale;
        var place = frame.Geometry.Layout.Points[system];
        var box = frame.Geometry.BodyAt(system, scale);

        // The ring's outer edge ends where the name begins.
        box.Inflate(MapGeometry.Gap - (width / 2), MapGeometry.Gap - (width / 2));
        var ring = new SKRect(
            ((place.X * scale) + box.Left) * pixel, ((place.Y * scale) + box.Top) * pixel,
            ((place.X * scale) + box.Right) * pixel, ((place.Y * scale) + box.Bottom) * pixel);
        _ring.Color = colour;
        _ring.StrokeWidth = width * pixel;
        float corner = (frame.Geometry.CornerAt(system, scale) + MapGeometry.Gap) * pixel;
        canvas.DrawRoundRect(ring, corner, corner, _ring);

        // A selected system always shows its name, even where there is no room for it.
        var geometry = frame.Geometry;
        if (!geometry.Names[system].IsShownAt(scale) && !geometry.Cards[system].IsShownAt(scale))
        {
            string name = geometry.Scene.Systems[system].Name.In(geometry.Text.Language);
            var size = geometry.Text.Measure(name, TextStyle.SystemName);
            const float Edge = SpriteAtlas.Halo;
            var picture = _atlas!.Text(name, TextStyle.SystemName, frame.Theme.SystemName);
            float left = MathF.Round(ring.MidX - (((size.Width / 2) + Edge) * pixel)), top = MathF.Round(ring.Bottom + pixel);
            var target = SKRect.Create(left, top, picture.Width * pixel / _atlas.PixelScale, picture.Height * pixel / _atlas.PixelScale);
            _ring.Style = SKPaintStyle.Fill;
            _ring.Color = frame.Theme.Background;
            canvas.DrawRoundRect(target, 3 * pixel, 3 * pixel, _ring);
            _ring.Style = SKPaintStyle.Stroke;
            _atlas.DrawPicture(canvas, picture, target);
        }
    }
}
