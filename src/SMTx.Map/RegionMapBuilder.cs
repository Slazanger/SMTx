using SkiaSharp;
using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>
/// One region on its own, with the systems just beyond its gates. The region is as CCP drew it. On CCP's map the systems beyond are often far away, so here each gets a
/// free place beside the system it is reached from. Only the schematic layout is changed: real positions stay as they are.
/// </summary>
public static class RegionMapBuilder
{
    // All in multiples of the usual distance between neighbouring systems.
    private const float Wide = 1.7f, High = 1.15f, Beside = 0.55f, Best = 1.4f, FurthestKept = 3, Crowd = 2.6f;
    private const int Directions = 24, Passes = 4;
    private static readonly float[] Distances = [1.1f, 1.4f, 1.8f, 2.3f, 2.9f, 3.6f, 4.5f];

    // How much each fault of a place counts against it.
    private const float Covers = 60, Touches = 22, Crosses = 7, Turned = 1.2f, Long = 1.5f, Crowded = 1.6f, Outside = 0.8f;

    /// <param name="spacing">The usual distance between neighbouring systems on the whole map.</param>
    /// <param name="bridges">Jump bridges. Bridges that leave the region have their other end placed beside them.</param>
    public static MapData Of(MapData data, RegionId region, float spacing, IEnumerable<(SystemId A, SystemId B)>? bridges = null)
    {
        (SystemId A, SystemId B)[] outward = [.. (bridges ?? []).Where(bridge => data.Find(bridge.A) is { } a && data.Find(bridge.B) is { } b && a.Region == region != (b.Region == region))];
        var part = MapExtract.OfRegion(data, region, outward);
        var places = part.Systems.ToDictionary(system => system.Id, system => new SKPoint((float)system.Schematic.X, (float)system.Schematic.Y));
        var links = part.Gates.Select(gate => (gate.A, gate.B)).Concat(outward).Distinct().ToArray();
        Place([.. part.Systems.Where(system => system.Region != region).Select(system => system.Id)], places, links, spacing);

        return new MapData(part.Source, part.Regions, part.Constellations,
            part.Systems.Select(system => system.Region == region ? system : system with { Schematic = new PlanePosition(places[system.Id].X, places[system.Id].Y) }),
            part.Gates, part.PointsOfInterest);
    }

    private static void Place(SystemId[] beyond, Dictionary<SystemId, SKPoint> places, (SystemId A, SystemId B)[] links, float spacing)
    {
        var real = beyond.ToDictionary(system => system, system => places[system]);
        var linked = links.SelectMany(link => new[] { (From: link.A, To: link.B), (From: link.B, To: link.A) }).ToLookup(link => link.From, link => link.To);
        var others = beyond.ToHashSet();
        foreach (var system in beyond)
        {
            places.Remove(system);
        }

        var bounds = MapLayout.BoundsOf(places.Values);

        // Systems with several gates have the least choice. Later passes know where all the others went.
        SystemId[] order = [.. beyond.OrderByDescending(system => linked[system].Count(other => !others.Contains(other))).ThenBy(system => system.Value)];
        for (int pass = 0; pass < Passes; pass++)
        {
            bool moved = false;
            foreach (var system in order)
            {
                SKPoint? before = places.Remove(system, out var old) ? old : null;
                var lines = links.Where(link => link.A != system && link.B != system && places.ContainsKey(link.A) && places.ContainsKey(link.B))
                    .Select(link => (From: places[link.A], To: places[link.B], link.A, link.B)).ToArray();
                var gates = linked[system].Where(places.ContainsKey).Select(other => (Id: other, Place: places[other], IsOutside: others.Contains(other))).ToArray();
                var (best, least) = (real[system], float.MaxValue);
                foreach (var place in Candidates(real[system], before, [.. gates.Where(gate => !gate.IsOutside).Select(gate => gate.Place)], spacing))
                {
                    float faults = Faults(place, least);
                    if (faults < least)
                    {
                        (best, least) = (place, faults);
                    }
                }

                places[system] = best;
                moved |= best != before;

                float Faults(SKPoint place, float giveUp)
                {
                    // Outside the region is best, but far outside makes everything smaller.
                    float faults = Outside * (Math.Max(Math.Max(bounds.Left - place.X, place.X - bounds.Right), 0) + Math.Max(Math.Max(bounds.Top - place.Y, place.Y - bounds.Bottom), 0)) / spacing;
                    foreach (var gate in gates)
                    {
                        // A line between two systems that are both outside may be longer, and says nothing about the direction.
                        float length = SKPoint.Distance(gate.Place, place) / spacing;
                        faults += Math.Abs(length - Best) * (gate.IsOutside ? Long / 3 : Long);
                        if (!gate.IsOutside)
                        {
                            faults += Turned * (1 - Cosine(place - gate.Place, real[system] - gate.Place));
                        }
                    }

                    foreach (var (id, other) in places)
                    {
                        // Leaves room for a name above or below each system.
                        float x = (other.X - place.X) / (Wide * spacing), y = (other.Y - place.Y) / (High * spacing), apart = MathF.Sqrt((x * x) + (y * y));
                        faults += apart < 1 ? Covers * (1.2f - apart) : 0;
                        faults += others.Contains(id) ? 0 : Crowded * Math.Max(1 - (SKPoint.Distance(other, place) / (Crowd * spacing)), 0);
                        foreach (var gate in gates)
                        {
                            faults += gate.Id != id && DistanceToLine(other, place, gate.Place) < Beside * spacing ? Touches : 0;
                        }

                        if (faults >= giveUp)
                        {
                            return faults;
                        }
                    }

                    foreach (var line in lines)
                    {
                        faults += DistanceToLine(place, line.From, line.To) < Beside * spacing ? Touches : 0;
                        foreach (var gate in gates)
                        {
                            faults += gate.Id != line.A && gate.Id != line.B && Cross(place, gate.Place, line.From, line.To) ? Crosses : 0;
                        }
                    }

                    return faults;
                }
            }

            if (!moved)
            {
                break;
            }
        }
    }

    private static IEnumerable<SKPoint> Candidates(SKPoint real, SKPoint? before, SKPoint[] gates, float spacing)
    {
        // If several are equally good, the first wins, so nothing moves without a reason.
        if (before is { } place)
        {
            yield return place;
        }

        if (gates.Any(gate => SKPoint.Distance(gate, real) < FurthestKept * spacing))
        {
            yield return real;
        }

        foreach (var gate in gates)
        {
            foreach (float distance in Distances)
            {
                for (int i = 0; i < Directions; i++)
                {
                    var (sin, cos) = MathF.SinCos(i * MathF.Tau / Directions);
                    yield return new SKPoint(gate.X + (cos * distance * spacing), gate.Y + (sin * distance * spacing));
                }
            }
        }
    }

    private static float Cosine(SKPoint a, SKPoint b) => a.Length * b.Length is > 0 and var length ? ((a.X * b.X) + (a.Y * b.Y)) / length : 1;

    private static float DistanceToLine(SKPoint place, SKPoint from, SKPoint to)
    {
        SKPoint along = to - from, start = place - from;
        float part = along.LengthSquared > 0 ? Math.Clamp(((start.X * along.X) + (start.Y * along.Y)) / along.LengthSquared, 0, 1) : 0;
        return SKPoint.Distance(place, new SKPoint(from.X + (along.X * part), from.Y + (along.Y * part)));
    }

    private static bool Cross(SKPoint a, SKPoint b, SKPoint c, SKPoint d)
    {
        return Side(a, b, c) != Side(a, b, d) && Side(c, d, a) != Side(c, d, b);

        static bool Side(SKPoint from, SKPoint to, SKPoint place) => ((to.X - from.X) * (place.Y - from.Y)) - ((to.Y - from.Y) * (place.X - from.X)) > 0;
    }
}
