using SkiaSharp;

namespace SMTx.Map;

/// <summary>Shapes and texts in one image, so that a whole layer is a single draw call.</summary>
internal sealed class SpriteAtlas : IDisposable
{
    /// <summary>Room around each text for its dark edge, in device-independent pixels.</summary>
    public const float Halo = 2;

    /// <summary>Every graphics card that can run the app has textures of this size. Larger ones may be refused.</summary>
    public const int MostWidth = 8192, MostHeight = 6144;
    private const int UsualWidth = 4096;
    private const float IconPixels = 12;

    private readonly Dictionary<(string, TextStyle, uint), SKRect> _texts = [];
    private readonly Dictionary<string, SKRect> _shapes = [];
    private readonly List<(SKRect Place, Action<SKCanvas, SKRect> Draw)> _pending = [];
    private SKImage? _image;
    private bool _onGpu;
    private readonly int _width;
    private float _x, _y, _row;

    private SpriteAtlas(MapGeometrySet geometries, MapTheme theme, float pixelScale, int width)
    {
        _width = width;
        PixelScale = pixelScale;
        var geometry = geometries.Schematic;
        var text = geometry.Text;
        AddShape(Shapes.Dot, (MapGeometry.DotRadius * 2) + 2, (MapGeometry.DotRadius * 2) + 2, (canvas, box, paint) =>
        {
            paint.Color = SKColors.Black;
            canvas.DrawOval(box, paint);
            box.Inflate(-pixelScale, -pixelScale);
            paint.Color = SKColors.White;
            canvas.DrawOval(box, paint);
        });
        AddShape(Shapes.SquareDot, (MapGeometry.DotRadius * 2) + 2, (MapGeometry.DotRadius * 2) + 2, (canvas, box, paint) =>
        {
            box.Inflate(-0.5f * pixelScale, -0.5f * pixelScale);
            paint.Color = SKColors.Black;
            canvas.DrawRect(box, paint);
            box.Inflate(-pixelScale, -pixelScale);
            paint.Color = SKColors.White;
            canvas.DrawRect(box, paint);
        });
        AddPill(Shapes.Pill, geometry.PillSize.Height / 2);
        AddPill(Shapes.SquarePill, 2);
        foreach (var icon in Enum.GetValues<MarkerIcon>())
        {
            AddShape(Shapes.Icon(icon), IconPixels * text.Size, IconPixels * text.Size, (canvas, box, paint) =>
            {
                using var path = SKPath.ParseSvgPathData(MarkerShapes.PathOf(icon));
                box.Inflate(-pixelScale, -pixelScale);
                canvas.Save();
                canvas.Translate(box.Left, box.Top);
                canvas.Scale(box.Width / 24);
                paint.Color = SKColors.Black;
                paint.Style = SKPaintStyle.StrokeAndFill;
                paint.StrokeWidth = 48 * pixelScale / box.Width;
                paint.StrokeJoin = SKStrokeJoin.Round;
                canvas.DrawPath(path, paint);
                paint.Color = SKColors.White;
                paint.Style = SKPaintStyle.Fill;
                canvas.DrawPath(path, paint);
                canvas.Restore();
            });
        }

        for (int direction = 0; direction < 8; direction++)
        {
            int turn = direction;
            AddShape(Shapes.Arrow(direction), MapGeometry.ExitArrow, MapGeometry.ExitArrow, (canvas, box, paint) =>
            {
                using var path = SKPath.ParseSvgPathData("M-4 0 H4 M0.5 -3.5 L4 0 L0.5 3.5");
                canvas.Save();
                canvas.Translate(box.MidX, box.MidY);
                canvas.RotateDegrees(turn * 45);
                canvas.Scale(pixelScale);
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = 1.4f;
                paint.StrokeCap = SKStrokeCap.Round;
                canvas.DrawPath(path, paint);
                canvas.Restore();
            });
        }

        void AddPill(string name, float round) => AddShape(name, geometry.PillSize.Width, geometry.PillSize.Height, (canvas, box, paint) =>
        {
            float corner = round * pixelScale;
            paint.Color = SKColors.Black;
            canvas.DrawRoundRect(box, corner, corner, paint);
            box.Inflate(-pixelScale, -pixelScale);
            paint.Color = SKColors.White;
            canvas.DrawRoundRect(box, corner - pixelScale, corner - pixelScale, paint);
        });
        AddShape(Shapes.Card, geometry.CardSize.Width, geometry.CardSize.Height, (canvas, box, paint) =>
        {
            float corner = 5 * pixelScale;
            paint.Color = theme.CardOutline;
            canvas.DrawRoundRect(box, corner, corner, paint);
            box.Inflate(-pixelScale, -pixelScale);
            paint.Color = theme.CardFill;
            canvas.DrawRoundRect(box, corner - pixelScale, corner - pixelScale, paint);
        });
        AddShape(Shapes.CardBar, geometry.CardBar, geometry.CardSize.Height, (canvas, box, paint) =>
        {
            // Rounded on the left, straight on the right.
            float corner = 5 * pixelScale;
            canvas.Save();
            canvas.ClipRect(box);
            box.Right += corner * 2;
            canvas.DrawRoundRect(box, corner, corner, paint);
            canvas.Restore();
        });

        foreach (var system in geometry.Scene.Systems)
        {
            var colour = MapTheme.Of(system.Security, geometry.Options);
            AddText(text, system.Name.In(text.Language), TextStyle.SystemName, theme.SystemName, theme.Background);
            AddText(text, system.Security.ToShortText(), TextStyle.Value, MapTheme.TextOn(colour), null);
        }

        foreach (var area in geometry.ConstellationNames)
        {
            AddText(text, area.Text, TextStyle.ConstellationName, theme.ConstellationName, theme.Background);
            AddText(text, area.Text, TextStyle.CardDetail, theme.ConstellationName, theme.Background);
        }

        foreach (var area in geometry.RegionNames)
        {
            AddText(text, area.Text, TextStyle.RegionName, theme.RegionName, theme.Background);
        }

        for (int more = 1; more <= Enum.GetValues<MarkerIcon>().Length; more++)
        {
            AddText(text, $"+{more}", TextStyle.Value, theme.SystemName, theme.Background);
        }

        foreach (var exit in geometries.Schematic.Exits.Concat(geometries.Geographic.Exits))
        {
            AddText(text, exit.ShortText, TextStyle.CardDetail, theme.ExitText, theme.Background);
            AddText(text, exit.LongText, TextStyle.CardDetail, theme.ExitText, theme.Background);
        }

    }

    /// <summary>Makes the image. With very large text on a very sharp screen it has fewer pixels than the screen, to stay within bounds.</summary>
    public static SpriteAtlas Create(MapGeometrySet geometries, MapTheme theme, float pixelScale)
    {
        var atlas = new SpriteAtlas(geometries, theme, pixelScale, UsualWidth);
        for (float scale = pixelScale; atlas.Height > MostHeight; scale *= 0.85f)
        {
            atlas = new SpriteAtlas(geometries, theme, scale, MostWidth);
        }

        atlas.Paint();
        return atlas;
    }

    public int Height => (int)(_y + _row);

    /// <summary>Pixels of the image for each device-independent pixel.</summary>
    public float PixelScale { get; }

    /// <summary>Where a text is in the image. The place includes the halo on every side.</summary>
    public SKRect Text(string text, TextStyle style, SKColor colour) => _texts[(text, style, (uint)colour)];

    public SKRect Shape(string shape) => _shapes[shape];

    /// <summary>A shader over the image. Uploads it on first use: a plain image would be copied to the GPU on every frame.</summary>
    public SKShader CreateShader(GRContext? gpu)
    {
        if (gpu is not null && !_onGpu)
        {
            var uploaded = _image!.ToTextureImage(gpu, false);
            if (uploaded is not null && uploaded != _image)
            {
                _image.Dispose();
                _image = uploaded;
            }

            _onGpu = true;
        }

        return _image!.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear));
    }

    public void DrawPicture(SKCanvas canvas, SKRect picture, SKRect target) => canvas.DrawImage(_image, picture, target);

    public void Dispose() => _image?.Dispose();

    private void AddShape(string name, float width, float height, Action<SKCanvas, SKRect, SKPaint> draw)
    {
        _shapes[name] = Reserve(width * PixelScale, height * PixelScale, (canvas, box) =>
        {
            using var paint = new SKPaint { IsAntialias = true, Color = SKColors.White };
            draw(canvas, box, paint);
        });
    }

    private void AddText(MapText fonts, string text, TextStyle style, SKColor colour, SKColor? halo)
    {
        if (_texts.ContainsKey((text, style, (uint)colour)))
        {
            return;
        }

        var size = fonts.Measure(text, style);
        float edge = Halo * PixelScale;
        _texts[(text, style, (uint)colour)] = Reserve((size.Width * PixelScale) + (edge * 2), (size.Height * PixelScale) + (edge * 2), (canvas, box) =>
        {
            using var font = fonts.CreateFont(style, text, PixelScale);
            using var paint = new SKPaint { IsAntialias = true };

            // Centred on the capitals, so that a value sits in the middle of its pill.
            var metrics = font.Metrics;
            float capitals = metrics.CapHeight > 0 ? metrics.CapHeight : font.Size * 0.7f;
            float baseline = MathF.Round(box.MidY + (capitals / 2));
            if (halo is { } dark)
            {
                paint.Color = dark;
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = 3 * PixelScale;
                paint.StrokeJoin = SKStrokeJoin.Round;
                canvas.DrawText(text, box.Left + edge, baseline, font, paint);
                paint.Style = SKPaintStyle.Fill;
            }

            paint.Color = colour;
            canvas.DrawText(text, box.Left + edge, baseline, font, paint);
        });
    }

    private SKRect Reserve(float width, float height, Action<SKCanvas, SKRect> draw)
    {
        // One empty pixel between neighbours, so that smoothing never picks up the next sprite.
        float fullWidth = MathF.Ceiling(width) + 1, fullHeight = MathF.Ceiling(height) + 1;
        if (_x + fullWidth > _width)
        {
            (_x, _y, _row) = (0, _y + _row, 0);
        }

        var place = SKRect.Create(_x, _y, width, height);
        _x += fullWidth;
        _row = Math.Max(_row, fullHeight);
        _pending.Add((place, draw));
        return place;
    }

    private void Paint()
    {
        using var surface = SKSurface.Create(new SKImageInfo(_width, Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Transparent);
        foreach (var (place, draw) in _pending)
        {
            draw(surface.Canvas, place);
        }

        _pending.Clear();
        _image = surface.Snapshot();
    }

    public static class Shapes
    {
        public const string Dot = "dot", SquareDot = "square dot", Pill = "pill", SquarePill = "square pill", Card = "card", CardBar = "card bar";

        public static string Icon(MarkerIcon icon) => $"icon {icon}";

        public static string Arrow(int direction) => $"arrow {direction}";
    }
}
