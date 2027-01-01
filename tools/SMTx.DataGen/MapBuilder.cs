using SMTx.Core.Maps;

namespace SMTx.DataGen;

/// <summary>Combines CCP's export with the hand-kept data. Anything that does not match is an error, never a guess.</summary>
internal static class MapBuilder
{
    /// <summary>CCP uses higher IDs for wormholes, abyssal space and other places that are not on the map.</summary>
    private const int NewEdenEnd = 31_000_000;

    /// <summary>CCP's 2D positions are in the order of 1e17. Dividing by this gives convenient numbers: neighbours are about 6 apart.</summary>
    private const double PlaneUnit = 1e15;

    /// <summary>
    /// CCP's type "Sun A0 (Blue Small)". The spectral class in the export says something else. Turnur, Zarzakh and the systems
    /// changed by the Triglavians have A0 stars of other types, which SMT does not mark either.
    /// </summary>
    private const int BlueStarType = 3801;

    private const double MetresPerAu = 149_597_870_700;

    public static (MapData Map, IReadOnlyList<string> Notes) Build(Export export, AuthoredData authored)
    {
        var notes = new List<string>();
        var systems = export.Systems.Where(s => s.Id < NewEdenEnd).ToList();
        var regionIds = systems.Select(s => s.Region).ToHashSet();
        var constellationIds = systems.Select(s => s.Constellation).ToHashSet();
        var systemNames = systems.ToDictionary(s => s.Id, s => s.Name.En);
        var regionNames = export.Regions.Where(r => regionIds.Contains(r.Id)).ToDictionary(r => r.Id, r => r.Name.En);

        CheckIds("ice-belts.csv", authored.IceBelts, systemNames);
        CheckIds("jove-observatories.csv", authored.JoveObservatories, systemNames);
        CheckIds("jove-gates.csv", authored.JoveGates, systemNames);
        CheckIds("hidden-regions.csv", authored.HiddenRegions, regionNames);
        CheckIds("invasion.csv", authored.Invasion.Select(i => KeyValuePair.Create(i.Key, i.Value.Name)), systemNames);
        CheckIds("points-of-interest.csv", authored.PointsOfInterest.Select(p => KeyValuePair.Create(p.System, p.Name)), systemNames);
        CheckIds("layout-corrections.csv", authored.LayoutCorrections.Select(c => KeyValuePair.Create(c.Key, c.Value.Name)), systemNames);

        CheckIds("frontlines.csv", authored.Frontlines.Select(f => KeyValuePair.Create(f.System, f.Name)), systemNames);
        if (authored.Frontlines.GroupBy(f => (f.System, f.Zone)).FirstOrDefault(places => places.Count() > 1) is { } twice)
        {
            throw new DataGenException($"frontlines.csv lists {twice.Key.System} twice for {twice.Key.Zone}.");
        }

        CheckIds("region-factions.csv", authored.RegionFactions.Select(f => KeyValuePair.Create(f.Key, f.Value.Name)), regionNames);

        var factions = export.Factions.ToDictionary(f => f.Id, f => Name(f.Name));
        var stations = export.Stations.CountBy(s => s.System).ToDictionary();
        var blueStars = export.Stars.Where(s => s.Type == BlueStarType).Select(s => s.System).ToHashSet();
        if (blueStars.Count == 0)
        {
            throw new DataGenException($"No star has type {BlueStarType}. CCP may have changed its star types.");
        }

        var map = new MapData(
            new MapDataSource(export.Release, export.Build),
            export.Regions.Where(r => regionIds.Contains(r.Id))
                .Select(r => new Region(new(r.Id), Name(r.Name), authored.HiddenRegions.ContainsKey(r.Id), Faction(r))),
            export.Constellations.Where(c => constellationIds.Contains(c.Id))
                .Select(c => new Constellation(new(c.Id), Name(c.Name), new(c.Region))),
            systems.Select(s => new SolarSystem(
                new(s.Id), Name(s.Name), new(s.Constellation), new(s.Region), new(s.SecurityStatus),
                new(s.Position.X, s.Position.Y, s.Position.Z),
                Schematic(s),
                stations.GetValueOrDefault(s.Id),
                (authored.IceBelts.ContainsKey(s.Id) ? SystemFeatures.IceBelt : 0)
                    | (authored.JoveObservatories.ContainsKey(s.Id) ? SystemFeatures.JoveObservatory : 0)
                    | (authored.JoveGates.ContainsKey(s.Id) ? SystemFeatures.JoveGate : 0)
                    | (blueStars.Contains(s.Id) ? SystemFeatures.BlueStar : 0),
                authored.Invasion.GetValueOrDefault(s.Id).Outcome,
                Math.Round(s.Radius / MetresPerAu, 1))),
            Gates(export, systemNames),
            authored.PointsOfInterest.Select(p => new PointOfInterest(new(p.System), p.Kind, p.Text)),
            export.Stargates.Select(g => new Stargate(new(g.System), new(g.Destination.System), new(g.Position.X, g.Position.Y, g.Position.Z))),
            export.Factions.Select(f => new Faction(new(f.Id), Name(f.Name))),
            Stations(export, authored, systemNames),
            authored.Frontlines.GroupBy(f => f.Zone).OrderBy(zone => zone.Key).Select(zone => new WarzoneMap(zone.Key, [.. zone.Select(f => new WarzonePlace(new(f.System), f.Place, f.Area))])));
        return (map, notes);

        LocalizedName? Faction(ExportRegion region) =>
            authored.RegionFactions.TryGetValue(region.Id, out var corrected)
                ? factions.Values.Where(name => name.English == corrected.Faction).Select(name => (LocalizedName?)name).SingleOrDefault()
                    ?? throw new DataGenException($"region-factions.csv: the export has no faction \"{corrected.Faction}\".")
            : region.Faction is not { } id ? null
            : factions.TryGetValue(id, out var name) ? name
            : throw new DataGenException($"{region.Name.En} belongs to unknown faction {id}.");

        PlanePosition Schematic(ExportSystem system)
        {
            if (authored.LayoutCorrections.TryGetValue(system.Id, out var moved))
            {
                return moved.Position;
            }

            var place = system.Position2D
                ?? throw new DataGenException($"{system.Name.En} ({system.Id}) has no 2D position. Add one to layout-corrections.csv.");

            // Y points up in CCP's plane, but down on a screen.
            return new PlanePosition(Math.Round(place.X / PlaneUnit, 3), Math.Round(-place.Y / PlaneUnit, 3) + 0.0);
        }

        void CheckIds(string file, IEnumerable<KeyValuePair<int, string>> rows, Dictionary<int, string> known)
        {
            foreach (var (id, name) in rows)
            {
                if (!known.TryGetValue(id, out string? current))
                {
                    throw new DataGenException($"{file} has {id} ({name}), which is not on the map in this export.");
                }

                if (current != name)
                {
                    notes.Add($"{file} calls {id} \"{name}\". The export now calls it \"{current}\".");
                }
            }
        }
    }

    private static LocalizedName Name(ExportTypeName name) =>
        LocalizedName.Create(name.En, new(name.De, name.Es, name.Fr, name.Ja, name.Ko, name.Ru, name.Zh));

    private static LocalizedName Name(ExportName name) =>
        LocalizedName.Create(name.En, new(name.De, name.Es, name.Fr, name.Ja, name.Ko, name.Ru, name.Zh));

    private static List<NpcStation> Stations(Export export, AuthoredData authored, Dictionary<int, string> known)
    {
        var owners = export.Corporations.ToDictionary(c => c.Id, c => Name(c.Name));
        var names = export.Services.ToDictionary(s => s.Id, s => Name(s.Name));
        foreach (var (service, name) in authored.StationServices)
        {
            if (!names.TryGetValue(service, out var current) || current.English != name)
            {
                throw new DataGenException($"station-services.csv has {service} ({name}), but the export has no service of that ID and name.");
            }
        }

        var operations = export.Operations.ToDictionary(o => o.Id, o => new StationOperation(o.Id, Name(o.Name),
            [.. authored.StationServices.Where(service => o.Services?.Contains(service.Service) == true).Select(service => names[service.Service])]));
        var orbits = export.Stations.Select(s => s.Orbit).ToHashSet();
        foreach (var (orbit, name) in authored.StationPlaces)
        {
            if (!orbits.Contains(orbit))
            {
                throw new DataGenException($"station-places.csv has {orbit} ({name}), where no station is in this export.");
            }
        }

        return [.. export.Stations.Where(s => known.ContainsKey(s.System)).Select(s => new NpcStation(
            s.Id, new(s.System), s.Planet ?? 0, s.Moon ?? 0,
            owners.TryGetValue(s.Owner, out var owner) ? owner : throw new DataGenException($"Station {s.Id} belongs to unknown corporation {s.Owner}."),
            operations.TryGetValue(s.Operation, out var operation) ? operation : throw new DataGenException($"Station {s.Id} has unknown operation {s.Operation}."),
            s.UseOperationName,
            authored.StationPlaces.TryGetValue(s.Orbit, out var place) ? place : null))];
    }

    private static IEnumerable<Gate> Gates(Export export, Dictionary<int, string> known)
    {
        var links = export.Stargates.Select(g => (From: g.System, To: g.Destination.System)).ToHashSet();
        foreach (var (from, to) in links)
        {
            if (!known.ContainsKey(from) || !known.ContainsKey(to) || !links.Contains((to, from)))
            {
                throw new DataGenException($"The stargate from {from} to {to} has no way back, or leaves the map.");
            }

            if (from < to)
            {
                yield return new Gate(new(from), new(to));
            }
        }
    }
}
