using SkiaSharp;

namespace SMTx.Map;

/// <summary>Shapes and texts in one image, so that a whole layer takes a single draw call.</summary>
internal sealed class SpriteAtlas : IDisposable
{
    /// <summary>Space around each text for its dark edge, in device-independent pixels.</summary>
    public const float Halo = 2;

    /// <summary>Every graphics card that can run the app supports textures of this size. Larger ones may be refused.</summary>
    public const int MaxWidth = 8192, MaxHeight = 6144;
    private const int DefaultWidth = 4096, OwnWidth = 2048;
    private const float IconPixels = 12;
    private static readonly SKColor LogoPlate = new(0xFF14181E);

    private readonly Dictionary<(string, TextStyle, uint), SKRect> _texts = [];
    private readonly Dictionary<string, SKRect> _shapes = [];
    private readonly Dictionary<byte[], SKRect> _logos = [];
    private readonly List<(SKRect Place, Action<SKCanvas, SKRect> Draw)> _pending = [];
    private SKImage? _image;
    private SKShader? _shader;
    private bool _onGpu;
    private readonly int _width;
    private float _x, _y, _row;

    private SpriteAtlas(float pixelScale, int width) => (PixelScale, _width) = (pixelScale, width);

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
        AddPill(Shapes.SquarePill, MapGeometry.SquareCorner);
        foreach (var icon in Enum.GetValues<MarkerIcon>())
        {
            AddPicture(Shapes.Icon(icon), IconPixels * text.Size, MarkerShapes.PathOf(icon));
        }

        // White with a dark edge, to be tinted when drawn.
        void AddPicture(string name, float size, string outline)
        {
            AddShape(name, size, size, (canvas, box, paint) =>
            {
                using var path = SKPath.ParseSvgPathData(outline);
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

        // Like pills: normally round, square for systems with stations.
        AddCard(Shapes.Card, geometry.CardCorner);
        AddCard(Shapes.SquareCard, MapGeometry.SquareCorner);
        AddCardBar(Shapes.CardBar, geometry.CardCorner);
        AddCardBar(Shapes.SquareCardBar, MapGeometry.SquareCorner);

        void AddCard(string name, float round) => AddShape(name, geometry.CardSize.Width, geometry.CardSize.Height, (canvas, box, paint) =>
        {
            float corner = round * pixelScale;
            paint.Color = theme.CardOutline;
            canvas.DrawRoundRect(box, corner, corner, paint);
            box.Inflate(-pixelScale, -pixelScale);
            paint.Color = theme.CardFill;
            canvas.DrawRoundRect(box, corner - pixelScale, corner - pixelScale, paint);
        });
        void AddCardBar(string name, float round) => AddShape(name, geometry.CardBar, geometry.CardSize.Height, (canvas, box, paint) =>
        {
            // The card's corners on the left, straight on the right.
            float corner = round * pixelScale;
            canvas.Save();
            canvas.ClipRect(box);
            box.Right += corner * 2;
            canvas.DrawRoundRect(box, corner, corner, paint);
            canvas.Restore();
        });

        AddBadge(Shapes.Badge, SKColors.White, null);
        AddBadge(Shapes.HollowBadge, new SKColor(0xFF202020), null);
        AddBadge(Shapes.KillBadge, SKColors.White, null, 3);
        AddBadge(Shapes.HollowKillBadge, new SKColor(0xFF202020), null, 3);
        AddBadge(Shapes.ClearBadge, SKColors.White, "M7 12.5 L10.5 16 L17 8.5");

        // Softer towards the edge, so that it looks like light and not like another mark.
        AddShape(Shapes.Glow, 48, 40, (canvas, box, paint) =>
        {
            canvas.Save();
            canvas.Translate(box.MidX, box.MidY);
            canvas.Scale(box.Width / 2, box.Height / 2);
            paint.Shader = SKShader.CreateRadialGradient(default, 1, [SKColors.White, SKColors.White.WithAlpha(190), SKColors.White.WithAlpha(0)], [0, 0.45f, 1], SKShaderTileMode.Clamp);
            canvas.DrawCircle(0, 0, 1, paint);
            paint.Shader.Dispose();
            canvas.Restore();
        });
        AddPicture(Shapes.Camp, 13, "M12 3 A9 9 0 1 1 11.99 3 Z M12 6 A6 6 0 1 0 12.01 6 Z M12 10 A2 2 0 1 1 11.99 10 Z M10.9 0 H13.1 V5 H10.9 Z M10.9 19 H13.1 V24 H10.9 Z M0 10.9 H5 V13.1 H0 Z M19 10.9 H24 V13.1 H19 Z");
        AddPicture(Shapes.Flag, 12, MarkerShapes.Bookmark);
        AddPicture(Shapes.Home, 12, MarkerShapes.Home);
        AddPicture(Shapes.Clone, 12, MarkerShapes.Clone);
        AddPicture(Shapes.Pin, MapGeometry.PinSize * text.Size, MarkerShapes.Pin);
        foreach (var kind in Enum.GetValues<GatewayKind>())
        {
            AddPicture(Shapes.Gateway(kind), MapGeometry.SignSize * text.Size, MarkerShapes.PathOf(kind));
        }

        foreach (var (size, body) in new[]
        {
            (ReachLayer.FrameSize.Dot, new SKSize(MapGeometry.DotRadius * 2, MapGeometry.DotRadius * 2)), (ReachLayer.FrameSize.Pill, geometry.PillSize), (ReachLayer.FrameSize.Card, geometry.CardSize),
        })
        {
            AddFrame(Shapes.Frame(size, corners: false), body, corners: false);
            AddFrame(Shapes.Frame(size, corners: true), body, corners: true);
        }

        void AddFrame(string name, SKSize body, bool corners) => AddShape(name, body.Width + 8, body.Height + 8, (canvas, box, paint) =>
        {
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 1.6f * pixelScale;
            box.Inflate(-0.8f * pixelScale, -0.8f * pixelScale);
            canvas.Save();
            if (corners)
            {
                // Leaves out the middle of each side.
                float gap = Math.Min(box.Width, box.Height) * 0.3f;
                canvas.ClipRect(new SKRect(box.Left + gap, box.Top - pixelScale, box.Right - gap, box.Bottom + pixelScale), SKClipOperation.Difference);
                canvas.ClipRect(new SKRect(box.Left - pixelScale, box.Top + gap, box.Right + pixelScale, box.Bottom - gap), SKClipOperation.Difference);
            }

            canvas.DrawRoundRect(box, 2 * pixelScale, 2 * pixelScale, paint);
            canvas.Restore();
        });
        AddShape(Shapes.Background, 48, 32, (canvas, box, paint) => canvas.DrawRoundRect(box, 9 * pixelScale, 9 * pixelScale, paint));

        void AddBadge(string name, SKColor fill, string? sign, float? round = null) => AddShape(name, geometry.BadgeSize.Width, geometry.BadgeSize.Height, (canvas, box, paint) =>
        {
            float corner = round * pixelScale ?? box.Height / 2;
            paint.Color = SKColors.Black;
            canvas.DrawRoundRect(box, corner, corner, paint);
            box.Inflate(-pixelScale, -pixelScale);
            paint.Color = SKColors.White;
            canvas.DrawRoundRect(box, corner - pixelScale, corner - pixelScale, paint);
            if (fill != SKColors.White)
            {
                box.Inflate(-1.3f * pixelScale, -1.3f * pixelScale);
                paint.Color = fill;
                canvas.DrawRoundRect(box, Math.Max(corner - (2.3f * pixelScale), 0), Math.Max(corner - (2.3f * pixelScale), 0), paint);
            }

            if (sign is not null)
            {
                using var path = SKPath.ParseSvgPathData(sign);
                canvas.Save();
                canvas.Translate(box.MidX, box.MidY);
                canvas.Scale(box.Height / 17);
                canvas.Translate(-12, -12);
                paint.Color = SKColors.Black;
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = 2.6f;
                paint.StrokeCap = SKStrokeCap.Round;
                canvas.DrawPath(path, paint);
                canvas.Restore();
            }
        });

        // Tinted when drawn, because the same number is needed on both filled and hollow badges.
        foreach (string count in Enumerable.Range(1, MapGeometry.LargestCount).Select(n => $"{n}").Concat(["!", "?", $"{MapGeometry.LargestCount}+"]))
        {
            AddText(text, count, TextStyle.Value, SKColors.White, null);
        }

        for (int i = 0; i < geometry.Scene.Systems.Length; i++)
        {
            var system = geometry.Scene.Systems[i];
            if (geometry.Scene.IsOutside(i))
            {
                AddText(text, system.Name.In(text.Language), TextStyle.SystemName, theme.ExitText, theme.Background);
                AddText(text, geometry.RegionOf(i), TextStyle.CardDetail, theme.ExitText, theme.Background);
            }

            var colour = theme.Body(MapTheme.Of(system.Security, geometry.Options));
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

    /// <summary>Creates the image. With very large text on a very sharp screen, it has fewer pixels than the screen, to stay within the size limit.</summary>
    public static SpriteAtlas Create(MapGeometrySet geometries, MapTheme theme, float pixelScale)
    {
        var atlas = new SpriteAtlas(geometries, theme, pixelScale, DefaultWidth);
        for (float scale = pixelScale; atlas.Height > MaxHeight; scale *= 0.85f)
        {
            atlas = new SpriteAtlas(geometries, theme, scale, MaxWidth);
        }

        atlas.Paint();
        return atlas;
    }

    /// <summary>Contains only a few texts and logos, for content that is not known when the map is created.</summary>
    /// <param name="texts">With the colours of the text and its edge.</param>
    /// <param name="logos">Image files. Files that cannot be read are left out.</param>
    /// <param name="logoSize">In device-independent pixels, including the plate behind it.</param>
    public static SpriteAtlas OfTexts(MapText fonts, float pixelScale, IReadOnlyList<(string Text, TextStyle Style, SKColor Colour, SKColor? Halo)> texts, IEnumerable<byte[]> logos, float logoSize)
    {
        List<(byte[] File, SKImage Picture)> pictures = [];
        foreach (byte[] file in logos.Distinct())
        {
            using var data = SKData.CreateCopy(file);
            if (SKImage.FromEncodedData(data) is { } picture)
            {
                pictures.Add((file, picture));
            }
        }

        SpriteAtlas atlas;
        float scale = pixelScale;
        do
        {
            atlas = new SpriteAtlas(scale, OwnWidth);
            foreach (var (text, style, colour, halo) in texts)
            {
                atlas.AddText(fonts, text, style, colour, halo);
            }

            foreach (var (file, picture) in pictures)
            {
                atlas.AddLogo(file, picture, logoSize);
            }

            scale *= 0.85f;
        }
        while (atlas.Height > MaxHeight);

        atlas.Paint();
        pictures.ForEach(logo => logo.Picture.Dispose());
        return atlas;
    }

    public int Height => (int)(_y + _row);

    /// <summary>The context that the picture was uploaded to. Null if the processor does the drawing.</summary>
    public GRContext? Gpu { get; private set; }

    /// <summary>Image pixels per device-independent pixel.</summary>
    public float PixelScale { get; }

    /// <summary>A text's position in the image, including the halo on every side.</summary>
    public SKRect Text(string text, TextStyle style, SKColor colour) => _texts[(text, style, (uint)colour)];

    public SKRect Shape(string shape) => _shapes[shape];

    /// <summary>A logo's position in the image. Null if its file could not be read.</summary>
    public SKRect? Logo(byte[] file) => _logos.TryGetValue(file, out var place) ? place : null;

    /// <summary>
    /// A shader over the image, owned by the atlas: do not dispose of it. Uploads the image, because a plain one would be copied to the GPU on every frame.
    /// A paint does not keep the shader's object alive. If nothing else did, the garbage collector could be the last to release the texture, at a time when there
    /// is no graphics
    /// context. That crashes the app in a browser.
    /// </summary>
    public SKShader CreateShader(GRContext? gpu)
    {
        Gpu = gpu;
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

        _shader?.Dispose();
        return _shader = _image!.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear));
    }

    public void DrawPicture(SKCanvas canvas, SKRect picture, SKRect target) => canvas.DrawImage(_image, picture, target);

    public void Dispose()
    {
        _shader?.Dispose();
        _image?.Dispose();
    }

    private void AddShape(string name, float width, float height, Action<SKCanvas, SKRect, SKPaint> draw)
    {
        _shapes[name] = Reserve(width * PixelScale, height * PixelScale, (canvas, box) =>
        {
            using var paint = new SKPaint { IsAntialias = true, Color = SKColors.White };
            draw(canvas, box, paint);
        });
    }

    /// <summary>On a dark plate, as in the game: many logos are light, and the background behind them has the logo's own main colour.</summary>
    private void AddLogo(byte[] file, SKImage picture, float size) => _logos[file] = Reserve(size * PixelScale, size * PixelScale, (canvas, box) =>
    {
        using var paint = new SKPaint { IsAntialias = true, Color = LogoPlate };
        canvas.DrawRoundRect(box, 4 * PixelScale, 4 * PixelScale, paint);
        box.Inflate(-PixelScale, -PixelScale);
        float scale = Math.Min(box.Width / picture.Width, box.Height / picture.Height);
        paint.Color = SKColors.White;
        canvas.DrawImage(picture, SKRect.Create(box.MidX - (picture.Width * scale / 2), box.MidY - (picture.Height * scale / 2), picture.Width * scale, picture.Height * scale),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), paint);
    });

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
        using var surface = SKSurface.Create(new SKImageInfo(_width, Math.Max(Height, 1), SKImageInfo.PlatformColorType, SKAlphaType.Premul));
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
        public const string Dot = "dot", SquareDot = "square dot", Pill = "pill", SquarePill = "square pill", Card = "card", SquareCard = "square card",
            CardBar = "card bar", SquareCardBar = "square card bar",
            Badge = "badge", HollowBadge = "hollow badge", ClearBadge = "clear badge", Glow = "glow", Background = "background",
            KillBadge = "kill badge", HollowKillBadge = "hollow kill badge", Camp = "camp", Flag = "flag", Home = "home", Clone = "clone", Pin = "pin";

        public static string Icon(MarkerIcon icon) => $"icon {icon}";

        public static string Gateway(GatewayKind kind) => $"gateway {kind}";

        public static string Frame(ReachLayer.FrameSize size, bool corners) => $"{(corners ? "corners" : "frame")} {size}";

        public static string Arrow(int direction) => $"arrow {direction}";
    }
}
