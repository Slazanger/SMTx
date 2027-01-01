using SkiaSharp;

namespace SMTx.Map;

/// <summary>A blank space that is completely surrounded by system areas.</summary>
/// <param name="Pieces">Triangles that fill the gap. Empty if the gap is tiny and covered by an area.</param>
/// <param name="Sides">The area sides that face the gap: the system, and the corner where the side begins.</param>
public sealed record AreaGap(AreaCorner[][] Pieces, (int System, int Side)[] Sides);

/// <summary>Finds the blank spaces between areas. Spaces that are open to the outside, or contain a system, do not count.</summary>
public static class AreaGaps
{
    // In squares of the usual distance between neighbours. Smaller gaps can lie over an area, where three areas meet and the sides of two of them do not quite.
    private const float Small = 0.005f;

    /// <param name="areas">From <see cref="SystemAreas"/>.</param>
    public static AreaGap[] Find(MapLayout layout, AreaCorner[][] areas)
    {
        var gaps = new List<AreaGap>();
        var done = new HashSet<(int, int)>();
        var near = new List<int>();
        float small = Small * layout.Spacing * layout.Spacing;
        for (int i = 0; i < areas.Length; i++)
        {
            for (int k = 0; k < areas[i].Length; k++)
            {
                if (!IsOpen(areas, i, k) || done.Contains((i, k)))
                {
                    continue;
                }

                var sides = new List<(int System, int Side)>();
                var ring = new List<SKPoint>();
                var at = (System: i, Side: k);
                while (done.Add(at))
                {
                    sides.Add(at);
                    Add(ring, areas[at.System][at.Side].Place);
                    Add(ring, areas[at.System][(at.Side + 1) % areas[at.System].Length].Place);
                    at = Next(areas, at);
                }

                if (ring.Count > 1 && ring[0] == ring[^1])
                {
                    ring.RemoveAt(ring.Count - 1);
                }

                // The outline of a group of areas runs in the same direction as their corners; the outline of a gap runs the opposite way.
                float turn = Turn(ring);
                if (ring.Count < 3 || turn >= 0)
                {
                    continue;
                }

                ring.Reverse();
                near.Clear();
                layout.Find(new SKRect(ring.Min(p => p.X), ring.Min(p => p.Y), ring.Max(p => p.X), ring.Max(p => p.Y)), near);
                if (!near.Any(system => Contains(ring, layout.Points[system])))
                {
                    gaps.Add(new AreaGap(-turn / 2 < small ? [.. Triangles(ring, small).Where(IsBlank)] : Triangles(ring, small), [.. sides]));
                }
            }
        }

        return [.. gaps];

        bool IsBlank(AreaCorner[] piece)
        {
            var middle = new SKPoint(piece.Average(corner => corner.Place.X), piece.Average(corner => corner.Place.Y));
            float far = layout.Spacing * 2; // further than any area reaches
            near.Clear();
            layout.Find(new SKRect(middle.X - far, middle.Y - far, middle.X + far, middle.Y + far), near);
            return !near.Any(system => Contains([.. areas[system].Select(corner => corner.Place)], middle));
        }
    }

    /// <summary>Whether there is nothing beyond a side. At the very end of a shared border, one area can know about the other but not the other way round.</summary>
    private static bool IsOpen(AreaCorner[][] areas, int system, int side) =>
        areas[system][side].Beyond is var beyond && (beyond < 0 || !areas[beyond].Any(corner => corner.Beyond == system));

    /// <summary>The next side along the edge, skipping every border with a neighbour and continuing on the neighbour's side of it.</summary>
    private static (int System, int Side) Next(AreaCorner[][] areas, (int System, int Side) at)
    {
        var (system, side) = (at.System, (at.Side + 1) % areas[at.System].Length);
        while (!IsOpen(areas, system, side))
        {
            int beyond = areas[system][side].Beyond, own = system;
            side = (Array.FindIndex(areas[beyond], corner => corner.Beyond == own) + 1) % areas[beyond].Length;
            system = beyond;
        }

        return (system, side);
    }

    private static void Add(List<SKPoint> ring, SKPoint place)
    {
        if (ring.Count == 0 || ring[^1] != place)
        {
            ring.Add(place);
        }
    }

    private static float Turn(List<SKPoint> ring) => ring.Select((a, k) => Cross(ring[0], a, ring[(k + 1) % ring.Count])).Sum();

    private static float Cross(SKPoint a, SKPoint b, SKPoint c) => ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));

    private static bool Contains(List<SKPoint> ring, SKPoint place)
    {
        bool inside = false;
        for (int k = 0; k < ring.Count; k++)
        {
            var (a, b) = (ring[k], ring[(k + 1) % ring.Count]);
            if (a.Y > place.Y != b.Y > place.Y && place.X < a.X + ((b.X - a.X) * (place.Y - a.Y) / (b.Y - a.Y)))
            {
                inside = !inside;
            }
        }

        return inside;
    }

    /// <summary>Triangles that fill an area, whatever its shape.</summary>
    internal static AreaCorner[][] Triangles(AreaCorner[] area, float slack) => Triangles([.. area.Select(corner => corner.Place)], slack);

    /// <summary>Cuts off one corner after another, wherever the triangle contains no other corner.</summary>
    /// <param name="slack">How far a corner may reach into a triangle, as the size it makes with a side. Otherwise, corners that are almost on a side would block
    /// everything.</param>
    private static AreaCorner[][] Triangles(List<SKPoint> ring, float slack)
    {
        var left = new List<SKPoint>(ring);
        var pieces = new List<AreaCorner[]>();
        while (left.Count > 2)
        {
            int ear = Ear(0);
            for (float more = slack / 1000; ear < 0 && more <= slack * 2; more *= 10)
            {
                ear = Ear(more);
            }

            if (ear < 0)
            {
                break;
            }

            var (a, b, c) = Corner(ear);
            if (Cross(a, b, c) > 0)
            {
                pieces.Add([new(a, -1), new(b, -1), new(c, -1)]);
            }

            left.RemoveAt(ear);
        }

        return [.. pieces];

        (SKPoint A, SKPoint B, SKPoint C) Corner(int k) => (left[(k + left.Count - 1) % left.Count], left[k], left[(k + 1) % left.Count]);

        int Ear(float most) => Enumerable.Range(0, left.Count).FirstOrDefault(k => IsEar(k, most), -1);

        bool IsEar(int k, float most)
        {
            var (a, b, c) = Corner(k);
            return Cross(a, b, c) >= -most && !left.Any(p => p != a && p != b && p != c && Cross(a, b, p) >= most && Cross(b, c, p) >= most && Cross(c, a, p) >= most);
        }
    }
}
