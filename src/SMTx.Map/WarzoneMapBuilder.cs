using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>A map of a single warzone, with every system placed as on EVE's website. The gates come from the game, because the website is not always up to date
/// with them.</summary>
public static class WarzoneMapBuilder
{
    public static MapData Of(MapData data, WarzoneMap warzone)
    {
        var places = warzone.Places.ToDictionary(place => place.System, place => place.Place);
        var part = MapExtract.Of(data, places.Keys.ToHashSet());
        return new MapData(part.Source, part.Regions, part.Constellations, part.Systems.Select(system => system with { Schematic = places[system.Id] }), part.Gates, part.PointsOfInterest,
            warzones: [warzone]);
    }
}

/// <summary>Hand-drawn areas around systems. Unlike the areas in <see cref="SystemAreas"/>, they can have corners that point inwards.</summary>
public static class WarzoneAreas
{
    /// <summary>The corners of each system's area in the scene. Empty for systems that are only near the warzone.</summary>
    public static AreaCorner[][] Find(MapScene scene, WarzoneMap warzone)
    {
        // Neighbours share the same two corners, in reverse order.
        var sides = new Dictionary<(PlanePosition From, PlanePosition To), int>();
        var inside = warzone.Places.Where(place => place.IsInside && scene.IndexOf(place.System) >= 0).ToDictionary(place => scene.IndexOf(place.System), place => place.Area);
        foreach (var (system, area) in inside)
        {
            for (int k = 0; k < area.Length; k++)
            {
                sides[(area[k], area[(k + 1) % area.Length])] = system;
            }
        }

        return
        [
            .. Enumerable.Range(0, scene.Systems.Length).Select(system => inside.TryGetValue(system, out var area)
                ? area.Select((corner, k) => new AreaCorner(new((float)corner.X, (float)corner.Y), sides.GetValueOrDefault((area[(k + 1) % area.Length], corner), -1))).ToArray()
                : []),
        ];
    }
}
