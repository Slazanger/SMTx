using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>A warzone on its own, with every system where EVE's website has it. Gates are those of the game, because the website is not always up to date with them.</summary>
public static class WarzoneCut
{
    public static MapData Of(MapData data, WarzoneMap warzone)
    {
        var places = warzone.Places.ToDictionary(place => place.System, place => place.Place);
        var part = MapExtract.Of(data, places.Keys.ToHashSet());
        return new MapData(part.Source, part.Regions, part.Constellations, part.Systems.Select(system => system with { Schematic = places[system.Id] }), part.Gates, part.PointsOfInterest,
            warzones: [warzone]);
    }
}

/// <summary>The areas of systems as somebody drew them. Unlike those of <see cref="SystemAreas"/> they can have corners that point inwards.</summary>
public static class WarzoneAreas
{
    /// <summary>The corners of the area of each system in the scene. None for systems that are only near the warzone.</summary>
    public static AreaCorner[][] Find(MapScene scene, WarzoneMap warzone)
    {
        // Neighbours have the same two corners, in the other order.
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
