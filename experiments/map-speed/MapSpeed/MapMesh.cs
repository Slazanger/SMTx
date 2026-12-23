using System.Diagnostics;
using SkiaSharp;

namespace MapSpeed;

public enum Refresh
{
    /// <summary>Built once. Everything grows with the zoom, so lines and text blur.</summary>
    Never,

    /// <summary>Rebuilt when the zoom has moved 15% from the one it was built for.</summary>
    InSteps,

    /// <summary>Rebuilt for every new zoom: always exact.</summary>
    EveryFrame,
}

/// <summary>
/// The whole map as three cached meshes: gates, systems, names. Line width, line edges, dots and text keep their
/// size on screen, so all three depend on the zoom and have to be rebuilt when it changes. Panning rebuilds nothing.
/// Used from the render thread only.
/// </summary>
public sealed class MapMesh(MapData map, float pixelScale) : IDisposable
{
    private const int DotCell = 64;
    private static readonly SKSamplingOptions Smooth = new(SKFilterMode.Linear, SKMipmapMode.Linear);
    private static readonly SKColor[] SecurityColours = [SKColors.LimeGreen, SKColors.Orange, SKColors.Red];
    private static readonly SKColor GateColour = new(110, 130, 160);

    private readonly SKPaint _gatePaint = new() { Color = SKColors.White };
    private readonly SKPaint _dotPaint = new() { Color = SKColors.White };
    private readonly SKPaint _namePaint = new() { Color = SKColors.White };

    // Filled once, except for the positions, so that a rebuild allocates nothing on the managed side.
    private readonly SKPoint[] _gatePoints = new SKPoint[map.Gates.Length * 12];
    private readonly SKColor[] _gateColours = new SKColor[map.Gates.Length * 12];
    private readonly SKPoint[] _gateNormals = new SKPoint[map.Gates.Length];
    private readonly SKPoint[] _dotPoints = new SKPoint[map.Systems.Length * 6];
    private readonly SKPoint[] _dotTexture = new SKPoint[map.Systems.Length * 6];
    private readonly SKPoint[] _namePoints = new SKPoint[map.Systems.Length * 6];
    private readonly SKPoint[] _nameTexture = new SKPoint[map.Systems.Length * 6];
    private readonly SKSize[] _nameSizes = new SKSize[map.Systems.Length];

    private SKVertices? _gates, _dots, _names;
    private SKImage? _dotAtlas, _nameAtlas;
    private float _builtFor;
    private bool _onGpu;

    public double LastBuildMs { get; private set; }

    public void Draw(SKCanvas canvas, GRContext? gpu, SKMatrix camera, Refresh refresh)
    {
        LastBuildMs = 0;
        if (_dotAtlas is null)
        {
            Prepare();
        }

        if (gpu is not null && !_onGpu)
        {
            // Without this, Skia copies the atlases to the GPU again on every frame.
            _dotAtlas = _dotAtlas!.ToTextureImage(gpu, true);
            _nameAtlas = _nameAtlas!.ToTextureImage(gpu, true);
            SetShaders();
            _onGpu = true;
        }

        float zoom = camera.ScaleX;
        bool rebuild = _builtFor == 0 || refresh switch
        {
            Refresh.EveryFrame => zoom != _builtFor,
            Refresh.InSteps => zoom / _builtFor is > 1.15f or < 1 / 1.15f,
            _ => false,
        };
        if (rebuild)
        {
            long start = Stopwatch.GetTimestamp();
            Build(zoom);
            LastBuildMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        canvas.Save();
        canvas.Concat(in camera);
        canvas.DrawVertices(_gates!, SKBlendMode.Dst, _gatePaint);
        canvas.DrawVertices(_dots!, SKBlendMode.Dst, _dotPaint);
        canvas.DrawVertices(_names!, SKBlendMode.Dst, _namePaint);
        canvas.Restore();
    }

    private void Build(float zoom)
    {
        float pixel = 1 / zoom;
        float edge = 1.1f * pixelScale * pixel; // solid in the middle, fading to nothing here
        for (int i = 0, v = 0; i < map.Gates.Length; i++)
        {
            SKPoint a = map.Systems[map.Gates[i].A], b = map.Systems[map.Gates[i].B];
            var side = new SKPoint(_gateNormals[i].X * edge, _gateNormals[i].Y * edge);
            for (int s = 0; s < 2; s++, side = new(-side.X, -side.Y))
            {
                _gatePoints[v++] = a;
                _gatePoints[v++] = b;
                _gatePoints[v++] = a + side;
                _gatePoints[v++] = b;
                _gatePoints[v++] = b + side;
                _gatePoints[v++] = a + side;
            }
        }

        float dot = 4 * pixelScale * pixel, gap = 4.5f * pixelScale * pixel;
        for (int i = 0; i < map.Systems.Length; i++)
        {
            var at = map.Systems[i];
            Quad(_dotPoints, i, at.X - dot, at.Y - dot, dot * 2, dot * 2);
            var size = _nameSizes[i];
            Quad(_namePoints, i, at.X - size.Width * pixel / 2, at.Y + gap, size.Width * pixel, size.Height * pixel);
        }

        _gates?.Dispose();
        _dots?.Dispose();
        _names?.Dispose();
        _gates = SKVertices.CreateCopy(SKVertexMode.Triangles, _gatePoints, null, _gateColours);
        _dots = SKVertices.CreateCopy(SKVertexMode.Triangles, _dotPoints, _dotTexture, null);
        _names = SKVertices.CreateCopy(SKVertexMode.Triangles, _namePoints, _nameTexture, null);
        _builtFor = zoom;
    }

    private void Prepare()
    {
        for (int i = 0; i < map.Gates.Length; i++)
        {
            var d = map.Systems[map.Gates[i].B] - map.Systems[map.Gates[i].A];
            float length = Math.Max(d.Length, 0.0001f);
            _gateNormals[i] = new(-d.Y / length, d.X / length);
            for (int v = 0; v < 12; v++)
            {
                _gateColours[i * 12 + v] = v % 6 is 0 or 1 or 3 ? GateColour : GateColour.WithAlpha(0);
            }
        }

        using var dots = SKSurface.Create(new SKImageInfo(DotCell * 3, DotCell));
        using var paint = new SKPaint { IsAntialias = true };
        for (int i = 0; i < 3; i++)
        {
            paint.Color = SKColors.Black;
            dots.Canvas.DrawCircle(DotCell * (i + 0.5f), DotCell / 2f, 30, paint);
            paint.Color = SecurityColours[i];
            dots.Canvas.DrawCircle(DotCell * (i + 0.5f), DotCell / 2f, 24, paint);
        }

        _dotAtlas = dots.Snapshot();

        const int width = 2048;
        using var font = new SKFont(SKTypeface.Default, 11 * pixelScale);
        float row = MathF.Ceiling(15 * pixelScale), x = 0, y = 0;
        var places = new Dictionary<string, SKRect>();
        foreach (string name in map.Names)
        {
            if (places.ContainsKey(name))
            {
                continue;
            }

            float w = MathF.Ceiling(font.MeasureText(name)) + 2;
            if (x + w > width)
            {
                (x, y) = (0, y + row);
            }

            places[name] = SKRect.Create(x, y, w, row);
            x += w;
        }

        using var names = SKSurface.Create(new SKImageInfo(width, (int)(y + row)));
        paint.Color = SKColors.White;
        foreach (var (name, place) in places)
        {
            names.Canvas.DrawText(name, place.Left + 1, place.Top + 11 * pixelScale, font, paint);
        }

        _nameAtlas = names.Snapshot();
        for (int i = 0; i < map.Systems.Length; i++)
        {
            Quad(_dotTexture, i, map.Security[i] * DotCell, 0, DotCell, DotCell);
            var place = places[map.Names[i]];
            _nameSizes[i] = place.Size;
            Quad(_nameTexture, i, place.Left, place.Top, place.Width, place.Height);
        }

        SetShaders();
    }

    private void SetShaders()
    {
        _dotPaint.Shader = _dotAtlas!.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, Smooth);
        _namePaint.Shader = _nameAtlas!.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, Smooth);
    }

    private static void Quad(SKPoint[] target, int index, float x, float y, float width, float height)
    {
        int v = index * 6;
        target[v] = new(x, y);
        target[v + 1] = target[v + 3] = new(x + width, y);
        target[v + 2] = target[v + 5] = new(x, y + height);
        target[v + 4] = new(x + width, y + height);
    }

    public void Dispose()
    {
        _gates?.Dispose();
        _dots?.Dispose();
        _names?.Dispose();
    }
}
