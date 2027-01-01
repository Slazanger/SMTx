using SkiaSharp;

namespace SMTx.Map;

/// <summary>One picture from the atlas, at a fixed size on screen beside a point on the map.</summary>
/// <param name="Box">In device-independent pixels around the point.</param>
/// <param name="Picture">Its position in the atlas.</param>
/// <param name="Tint">Multiplied with the picture.</param>
internal readonly record struct Sprite(SKPoint Place, SKRect Box, SKRect Picture, SKColor Tint, float From, float Until);

/// <summary>A straight line between two points. The width is in device-independent pixels from the middle to the edge.</summary>
/// <param name="Far">Fades as the map zooms in, when labels take over.</param>
internal readonly record struct Line(SKPoint A, SKPoint B, SKColor Colour, float Width, bool Far = false);

internal static class Fade
{
    /// <summary>Marks fade in and out over a few per cent of zoom instead of popping.</summary>
    private const float Length = 1.08f;

    /// <param name="resting">When the zoom is at rest, a mark is either there or not: a faint name would look as if it meant something.</param>
    public static float At(float scale, float from, float until, bool resting)
    {
        if (resting)
        {
            return scale >= from && scale < until ? 1 : 0;
        }

        if (scale < from || scale >= until * Length)
        {
            return 0;
        }

        float arriving = from <= 0 ? 1 : ((scale / from) - 1) / (Length - 1);
        float leaving = float.IsPositiveInfinity(until) ? 1 : ((until * Length / scale) - 1) / (Length - 1);
        return Math.Clamp(Math.Min(arriving, leaving), 0, 1);
    }
}

/// <summary>
/// Many sprites as one mesh. Positions are in physical pixels at the scale the mesh was built for, so panning only moves the canvas
/// and a new scale rebuilds the mesh. The arrays are reused.
/// </summary>
internal sealed class SpriteMesh(Sprite[] sprites) : IDisposable
{
    private readonly SKPoint[] _points = new SKPoint[sprites.Length * 6];
    private readonly SKPoint[] _pictures = Pictures(sprites);
    private readonly SKColor[] _colours = new SKColor[sprites.Length * 6];
    private SKVertices? _vertices;

    /// <param name="scale">Device-independent pixels per layout unit.</param>
    /// <param name="snap">Put every sprite on whole pixels, which keeps text sharp. Not while zooming, as the text would tremble.</param>
    /// <param name="resting">The zoom has stopped.</param>
    public void Build(float scale, float pixelScale, bool snap, bool resting, float growth = 1)
    {
        bool any = false;
        for (int i = 0, v = 0; i < sprites.Length; i++, v += 6)
        {
            ref readonly var sprite = ref sprites[i];
            float visible = Fade.At(scale, sprite.From, sprite.Until, resting);
            if (visible <= 0)
            {
                Array.Clear(_points, v, 6);
                continue;
            }

            any = true;
            float left = ((sprite.Place.X * scale) + (sprite.Box.Left * growth)) * pixelScale;
            float top = ((sprite.Place.Y * scale) + (sprite.Box.Top * growth)) * pixelScale;
            if (snap)
            {
                left = MathF.Round(left);
                top = MathF.Round(top);
            }

            float right = left + (sprite.Box.Width * growth * pixelScale), bottom = top + (sprite.Box.Height * growth * pixelScale);
            Quad(_points, v, left, top, right, bottom);
            var colour = visible < 1 ? sprite.Tint.WithAlpha((byte)(sprite.Tint.Alpha * visible)) : sprite.Tint;
            _colours.AsSpan(v, 6).Fill(colour);
        }

        _vertices?.Dispose();
        _vertices = any ? SKVertices.CreateCopy(SKVertexMode.Triangles, _points, _pictures, _colours) : null;
    }

    public void Draw(SKCanvas canvas, SKPaint atlas)
    {
        if (_vertices is not null)
        {
            canvas.DrawVertices(_vertices, SKBlendMode.Modulate, atlas);
        }
    }

    public void Dispose() => _vertices?.Dispose();

    private static SKPoint[] Pictures(Sprite[] sprites)
    {
        var result = new SKPoint[sprites.Length * 6];
        for (int i = 0; i < sprites.Length; i++)
        {
            var picture = sprites[i].Picture;
            Quad(result, i * 6, picture.Left, picture.Top, picture.Right, picture.Bottom);
        }

        return result;
    }

    private static void Quad(SKPoint[] target, int v, float left, float top, float right, float bottom)
    {
        target[v] = new(left, top);
        target[v + 1] = target[v + 3] = new(right, top);
        target[v + 2] = target[v + 5] = new(left, bottom);
        target[v + 4] = new(right, bottom);
    }
}

/// <summary>Areas of a single colour each, as one mesh. The mesh is in layout units and the canvas scales it, so zooming costs nothing.</summary>
internal sealed class AreaMesh : IDisposable
{
    private readonly SKVertices? _vertices;

    /// <param name="areas">Must be convex.</param>
    public AreaMesh((AreaCorner[] Corners, SKColor Colour)[] areas)
    {
        var points = new List<SKPoint>();
        var colours = new List<SKColor>();
        foreach (var (corners, colour) in areas)
        {
            for (int k = 2; k < corners.Length; k++)
            {
                points.AddRange([corners[0].Place, corners[k - 1].Place, corners[k].Place]);
                colours.AddRange([colour, colour, colour]);
            }
        }

        _vertices = points.Count > 0 ? SKVertices.CreateCopy(SKVertexMode.Triangles, [.. points], null, [.. colours]) : null;
    }

    /// <param name="scale">Physical pixels per layout unit.</param>
    public void Draw(SKCanvas canvas, SKPaint plain, float scale)
    {
        if (_vertices is not null)
        {
            canvas.Save();
            canvas.Scale(scale);
            canvas.DrawVertices(_vertices, SKBlendMode.Dst, plain);
            canvas.Restore();
        }
    }

    public void Dispose() => _vertices?.Dispose();
}

/// <summary>Many straight lines as one mesh, with soft edges created by vertex colours.</summary>
internal sealed class LineMesh : IDisposable
{
    private readonly Line[] _lines;
    private readonly SKPoint[] _normals, _points;
    private readonly SKColor[] _colours;
    private SKVertices? _vertices;

    public LineMesh(Line[] lines)
    {
        _lines = lines;
        _points = new SKPoint[lines.Length * 12];
        _colours = new SKColor[lines.Length * 12];
        _normals = new SKPoint[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            var along = lines[i].B - lines[i].A;
            float length = Math.Max(along.Length, 1e-6f);
            _normals[i] = new(-along.Y / length, along.X / length);
        }
    }

    /// <param name="farStrength">How visible long-distance lines are, from 0 to 1.</param>
    public void Build(float scale, float pixelScale, float farStrength = 1, float growth = 1)
    {
        float place = scale * pixelScale;
        for (int i = 0, v = 0; i < _lines.Length; i++)
        {
            ref readonly var line = ref _lines[i];
            var a = new SKPoint(line.A.X * place, line.A.Y * place);
            var b = new SKPoint(line.B.X * place, line.B.Y * place);
            float half = line.Width * growth * pixelScale;
            var side = new SKPoint(_normals[i].X * half, _normals[i].Y * half);
            var colour = line.Far ? line.Colour.WithAlpha((byte)(line.Colour.Alpha * farStrength)) : line.Colour;
            var clear = colour.WithAlpha(0);
            for (int s = 0; s < 2; s++, side = new(-side.X, -side.Y))
            {
                // Solid along the middle, fading out towards each side.
                (_points[v], _colours[v++]) = (a, colour);
                (_points[v], _colours[v++]) = (b, colour);
                (_points[v], _colours[v++]) = (a + side, clear);
                (_points[v], _colours[v++]) = (b, colour);
                (_points[v], _colours[v++]) = (b + side, clear);
                (_points[v], _colours[v++]) = (a + side, clear);
            }
        }

        _vertices?.Dispose();
        _vertices = _lines.Length > 0 ? SKVertices.CreateCopy(SKVertexMode.Triangles, _points, null, _colours) : null;
    }

    public void Draw(SKCanvas canvas, SKPaint plain)
    {
        if (_vertices is not null)
        {
            canvas.DrawVertices(_vertices, SKBlendMode.Dst, plain);
        }
    }

    public void Dispose() => _vertices?.Dispose();
}
