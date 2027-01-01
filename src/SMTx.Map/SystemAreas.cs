using SkiaSharp;

namespace SMTx.Map;

/// <summary>
/// A corner of a system's own area. <see cref="Beyond"/> is the system on the other side of the edge from here to the next corner, or -1 for open space.
/// </summary>
public readonly record struct AreaCorner(SKPoint Place, int Beyond);

/// <summary>Each system's own area: everything nearer to it than to any other system, up to a limit. Areas are convex, and neighbouring areas share a side.</summary>
public static class SystemAreas
{
    private const int Sides = 12;

    // In multiples of the usual distance between neighbours. Large enough for neighbouring areas to join up.
    private const float Reach = 1.6f;

    /// <summary>The corners of each system's area.</summary>
    public static AreaCorner[][] Find(MapLayout layout)
    {
        float radius = layout.Spacing * Reach;
        var areas = new AreaCorner[layout.Points.Length][];
        var near = new List<int>();
        var area = new List<AreaCorner>();
        var cut = new List<AreaCorner>();
        for (int i = 0; i < layout.Points.Length; i++)
        {
            var centre = layout.Points[i];
            area.Clear();
            for (int side = 0; side < Sides; side++)
            {
                var (sin, cos) = MathF.SinCos((side + 0.5f) * MathF.Tau / Sides);
                area.Add(new(new(centre.X + (radius * cos), centre.Y + (radius * sin)), -1));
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

            areas[i] = [.. area];
        }

        return areas;
    }

    /// <summary>Removes the part of an area that is nearer to another system. Each corner records what lies beyond the side that follows it.</summary>
    private static void CutOff(List<AreaCorner> area, List<AreaCorner> result, SKPoint own, SKPoint other, int otherIndex)
    {
        result.Clear();
        var direction = other - own;

        // Measured from halfway between them. Squaring full coordinates loses so much precision that two neighbours would not agree on their shared side, and the
        // background would show through.
        var half = new SKPoint((own.X + other.X) / 2, (own.Y + other.Y) / 2);
        float Side(SKPoint p) => ((p.X - half.X) * direction.X) + ((p.Y - half.Y) * direction.Y); // above zero is nearer to the other system
        for (int k = 0; k < area.Count; k++)
        {
            var (a, beyond) = area[k];
            var b = area[(k + 1) % area.Count].Place;
            float sideA = Side(a), sideB = Side(b);
            if (sideA <= 0)
            {
                result.Add(new(a, beyond));
            }

            if (sideA <= 0 != sideB <= 0)
            {
                float part = sideA / (sideA - sideB);
                var crossing = new SKPoint(a.X + ((b.X - a.X) * part), a.Y + ((b.Y - a.Y) * part));

                // On the way out, the new side follows. On the way back in, the old side continues.
                result.Add(new(crossing, sideA <= 0 ? otherIndex : beyond));
            }
        }
    }
}
