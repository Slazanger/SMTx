using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>
/// Small maps cut out of the whole map, for windows that only show a character's surroundings. They are drawn like the whole map, by the same renderer, and cost much
/// less, because there is less in them.
/// </summary>
public static class MapExtract
{
    // Any length will do, as the camera fits it to the window. It should be much more than one, because the camera treats smaller maps as if their size were one.
    private const double Row = 100;

    /// <summary>One region as it appears on the whole map, with the systems just beyond its gates.</summary>
    /// <param name="bridges">Jump bridges. The far ends of bridges that leave the region are included too, so that their lines point the right way.</param>
    public static MapData OfRegion(MapData data, RegionId region, IEnumerable<(SystemId A, SystemId B)>? bridges = null)
    {
        var systems = data.Systems.Where(system => system.Region == region).Select(system => system.Id).ToHashSet();
        foreach (var gate in data.Gates)
        {
            bool a = data[gate.A].Region == region, b = data[gate.B].Region == region;
            if (a != b)
            {
                systems.Add(a ? gate.B : gate.A);
            }
        }

        return Of(data, systems, bridges);
    }

    /// <summary>A set of systems, at their positions on the whole map.</summary>
    /// <param name="bridges">As for a region.</param>
    public static MapData Of(MapData data, IReadOnlySet<SystemId> systems, IEnumerable<(SystemId A, SystemId B)>? bridges = null) =>
        Cut(data, systems.Union((bridges ?? []).Where(bridge => systems.Contains(bridge.A) || systems.Contains(bridge.B)).SelectMany(bridge => new[] { bridge.A, bridge.B })).ToHashSet());

    /// <summary>
    /// Systems in rows by distance: the start at the top, below it the systems one jump away, and so on. Their real positions play no part, so they all belong to
    /// one area without a name.
    /// </summary>
    /// <param name="jumps">The systems, each with its distance. The start has distance 0.</param>
    /// <param name="shape">The window's width divided by its height.</param>
    public static MapData InRows(MapData data, IReadOnlyDictionary<SystemId, int> jumps, double shape)
    {
        var next = data.Gates.Where(gate => jumps.ContainsKey(gate.A) && jumps.ContainsKey(gate.B))
            .SelectMany(gate => new[] { (From: gate.A, To: gate.B), (From: gate.B, To: gate.A) }).ToLookup(link => link.From, link => link.To);
        int rows = jumps.Count == 0 ? 0 : jumps.Values.Max();
        double width = Math.Max(rows, 1) * Row * Math.Clamp(shape, 0.2, 5);
        var places = new Dictionary<SystemId, PlanePosition>();
        for (int row = 0; row <= rows; row++)
        {
            // Below the systems they are reached from, so that few lines cross.
            var here = jumps.Where(system => system.Value == row).Select(system => system.Key)
                .OrderBy(system => next[system].Where(other => jumps[other] == row - 1).Select(other => places[other].X).DefaultIfEmpty(0).Average()).ThenBy(system => system.Value).ToList();
            for (int i = 0; i < here.Count; i++)
            {
                // Every other system is a bit lower, so that gates within the row do not run through the systems between them, and there is more room for names.
                double lower = here.Count > 2 && i % 2 == 1 ? Row * 0.4 : 0;
                places.Add(here[i], new PlanePosition(width * (i + 0.5) / here.Count, (row * Row) + lower));
            }
        }

        var region = new Region(new RegionId(0), new LocalizedName(""));
        var constellation = new Constellation(new ConstellationId(0), new LocalizedName(""), region.Id);
        return new MapData(data.Source, [region], [constellation],
            data.Systems.Where(system => places.ContainsKey(system.Id)).Select(system => system with { Region = region.Id, Constellation = constellation.Id, Schematic = places[system.Id] }),
            data.Gates.Where(gate => places.ContainsKey(gate.A) && places.ContainsKey(gate.B)), data.PointsOfInterest.Where(point => places.ContainsKey(point.System)));
    }

    private static MapData Cut(MapData data, IReadOnlySet<SystemId> wanted)
    {
        SolarSystem[] systems = [.. data.Systems.Where(system => wanted.Contains(system.Id))];
        var constellations = systems.Select(system => system.Constellation).ToHashSet();
        var regions = systems.Select(system => system.Region).ToHashSet();
        return new MapData(data.Source, data.Regions.Where(region => regions.Contains(region.Id)), data.Constellations.Where(constellation => constellations.Contains(constellation.Id)),
            systems, data.Gates.Where(gate => wanted.Contains(gate.A) && wanted.Contains(gate.B)), data.PointsOfInterest.Where(point => wanted.Contains(point.System)));
    }
}
