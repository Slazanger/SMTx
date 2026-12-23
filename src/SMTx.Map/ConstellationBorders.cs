using SkiaSharp;

namespace SMTx.Map;

/// <summary>A piece of a constellation's border. <see cref="Other"/> is the constellation beyond it, or -1 for open space.</summary>
public readonly record struct BorderPiece(SKPoint A, SKPoint B, int Own, int Other);

/// <summary>
/// Borders built from each system's own area: everything nearer to it than to any other system, up to a limit. Where two
/// areas of different constellations meet, or an area ends, there is a border (decision 0004).
/// </summary>
public static class ConstellationBorders
{
    private const int Sides = 12;

    // In usual distances between neighbours. Large enough for the areas of neighbours to join up.
    private const float Reach = 0.85f;

    /// <param name="constellations">A number for the constellation of each system.</param>
    public static BorderPiece[] Find(MapLayout layout, int[] constellations)
    {
        float radius = layout.Spacing * Reach;
        var pieces = new List<BorderPiece>();
        var near = new List<int>();
        var area = new List<(SKPoint From, int Beyond)>();
        var cut = new List<(SKPoint From, int Beyond)>();
        for (int i = 0; i < layout.Points.Length; i++)
        {
            var centre = layout.Points[i];
            area.Clear();
            for (int side = 0; side < Sides; side++)
            {
                var (sin, cos) = MathF.SinCos((side + 0.5f) * MathF.Tau / Sides);
                area.Add((new(centre.X + (radius * cos), centre.Y + (radius * sin)), -1));
            }

            near.Clear();
            layout.Find(new SKRect(centre.X - (2 * radius), centre.Y - (2 * radius), centre.X + (2 * radius), centre.Y + (2 * radius)), near);
            foreach (int j in near)
            {
                if (j != i && layout.Points[j] != centre)
                {
                    CutOff(area, cut, centre, layout.Points[j], j);
                    (area, cut) = (cut, area);
                }
            }

            for (int k = 0; k < area.Count; k++)
            {
                int beyond = area[k].Beyond;
                bool border = beyond < 0 || (constellations[beyond] != constellations[i] && i < beyond);
                if (border)
                {
                    pieces.Add(new BorderPiece(area[k].From, area[(k + 1) % area.Count].From, constellations[i], beyond < 0 ? -1 : constellations[beyond]));
                }
            }
        }

        return [.. pieces];
    }

    /// <summary>Removes the part of an area that is nearer to another system. Each corner carries what lies beyond the side after it.</summary>
    private static void CutOff(List<(SKPoint From, int Beyond)> area, List<(SKPoint From, int Beyond)> result, SKPoint own, SKPoint other, int otherIndex)
    {
        result.Clear();
        var direction = other - own;
        float limit = ((other.X * other.X) + (other.Y * other.Y) - (own.X * own.X) - (own.Y * own.Y)) / 2;
        float Side(SKPoint p) => (p.X * direction.X) + (p.Y * direction.Y) - limit; // above zero is the other's
        for (int k = 0; k < area.Count; k++)
        {
            var (a, beyond) = area[k];
            var b = area[(k + 1) % area.Count].From;
            float sideA = Side(a), sideB = Side(b);
            if (sideA <= 0)
            {
                result.Add((a, beyond));
            }

            if (sideA <= 0 != sideB <= 0)
            {
                float part = sideA / (sideA - sideB);
                var crossing = new SKPoint(a.X + ((b.X - a.X) * part), a.Y + ((b.Y - a.Y) * part));

                // Going out, the new side follows. Coming back in, the old side goes on.
                result.Add((crossing, sideA <= 0 ? otherIndex : beyond));
            }
        }
    }
}
