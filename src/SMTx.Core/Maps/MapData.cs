using System.Collections.Frozen;
using System.Collections.Immutable;

namespace SMTx.Core.Maps;

[Flags]
public enum SystemFeatures
{
    None = 0,
    IceBelt = 1,
    JoveObservatory = 2,
    JoveGate = 4,

    /// <summary>A star of the type "Sun A0 (Blue Small)".</summary>
    BlueStar = 8,
}

/// <summary>How the Triglavian invasion of 2020 ended. Systems lost entirely are in Pochven, which is a region.</summary>
public enum InvasionOutcome
{
    None,
    EdencomMinorVictory,
    EdencomFortress,
    TriglavianMinorVictory,
}

public enum PointOfInterestKind
{
    MarketHub,
    Monument,
    Landmark,
}

/// <summary>Which export the data was made from.</summary>
public sealed record MapDataSource(string Release, int Build);

/// <param name="Hidden">In the export, but not open to players. Left off the map.</param>
/// <param name="Faction">The empire or pirate faction it belongs to. None where players rule.</param>
public sealed record Region(RegionId Id, LocalizedName Name, bool Hidden = false, LocalizedName? Faction = null);

public sealed record Constellation(ConstellationId Id, LocalizedName Name, RegionId Region);

/// <param name="RadiusAu">From the star to the edge, in astronomical units.</param>
public sealed record SolarSystem(
    SystemId Id,
    LocalizedName Name,
    ConstellationId Constellation,
    RegionId Region,
    SecurityStatus Security,
    SpacePosition Position,
    PlanePosition Schematic,
    int NpcStations = 0,
    SystemFeatures Features = SystemFeatures.None,
    InvasionOutcome Invasion = InvasionOutcome.None,
    double RadiusAu = 0);

/// <summary>Two systems joined by stargates. Always both ways; <see cref="A"/> has the lower ID.</summary>
public readonly record struct Gate(SystemId A, SystemId B);

/// <summary>One of the two ends of a gate, where kills happen.</summary>
/// <param name="Position">In metres from the star of its system.</param>
public readonly record struct Stargate(SystemId System, SystemId Destination, SpacePosition Position);

public sealed record Faction(FactionId Id, LocalizedName Name);

public sealed record PointOfInterest(SystemId System, PointOfInterestKind Kind, LocalizedName Description);

/// <summary>Everything about New Eden that does not change while the app runs.</summary>
public sealed class MapData
{
    private readonly FrozenDictionary<RegionId, Region> _regions;
    private readonly FrozenDictionary<ConstellationId, Constellation> _constellations;
    private readonly FrozenDictionary<SystemId, SolarSystem> _systems;
    private readonly FrozenDictionary<FactionId, Faction> _factions;
    private readonly ILookup<SystemId, Stargate> _stargates;

    public MapData(
        MapDataSource source,
        IEnumerable<Region> regions,
        IEnumerable<Constellation> constellations,
        IEnumerable<SolarSystem> systems,
        IEnumerable<Gate> gates,
        IEnumerable<PointOfInterest> pointsOfInterest,
        IEnumerable<Stargate>? stargates = null,
        IEnumerable<Faction>? factions = null)
    {
        Source = source;
        Regions = [.. regions];
        Constellations = [.. constellations];
        Systems = [.. systems];
        Gates = [.. gates];
        PointsOfInterest = [.. pointsOfInterest];
        Stargates = [.. stargates ?? []];
        Factions = [.. factions ?? []];

        _regions = Regions.ToFrozenDictionary(region => region.Id);
        _constellations = Constellations.ToFrozenDictionary(constellation => constellation.Id);
        _systems = Systems.ToFrozenDictionary(system => system.Id);
        _factions = Factions.ToFrozenDictionary(faction => faction.Id);
        _stargates = Stargates.ToLookup(gate => gate.System);
        CheckReferences();
    }

    public MapDataSource Source { get; }

    public ImmutableArray<Region> Regions { get; }

    public ImmutableArray<Constellation> Constellations { get; }

    public ImmutableArray<SolarSystem> Systems { get; }

    public ImmutableArray<Gate> Gates { get; }

    public ImmutableArray<PointOfInterest> PointsOfInterest { get; }

    public ImmutableArray<Stargate> Stargates { get; }

    public ImmutableArray<Faction> Factions { get; }

    public Region this[RegionId id] => _regions[id];

    public Constellation this[ConstellationId id] => _constellations[id];

    public SolarSystem this[SystemId id] => _systems[id];

    /// <summary>The systems one gate away, in the order of their names.</summary>
    public IEnumerable<SolarSystem> NeighboursOf(SystemId id) => Gates
        .Where(gate => gate.A == id || gate.B == id)
        .Select(gate => _systems[gate.A == id ? gate.B : gate.A])
        .OrderBy(system => system.Name.English, StringComparer.Ordinal);

    public SolarSystem? Find(SystemId id) => _systems.GetValueOrDefault(id);

    public Constellation? Find(ConstellationId id) => _constellations.GetValueOrDefault(id);

    public Faction? Find(FactionId id) => _factions.GetValueOrDefault(id);

    public IEnumerable<Stargate> StargatesIn(SystemId id) => _stargates[id];

    private void CheckReferences()
    {
        foreach (var constellation in Constellations)
        {
            Require(_regions.ContainsKey(constellation.Region), $"Constellation {constellation.Id} is in unknown region {constellation.Region}.");
        }

        foreach (var system in Systems)
        {
            Require(_constellations.TryGetValue(system.Constellation, out var constellation) && constellation.Region == system.Region,
                $"System {system.Id} does not match constellation {system.Constellation} in region {system.Region}.");
        }

        foreach (var gate in Gates)
        {
            Require(gate.A.Value < gate.B.Value && _systems.ContainsKey(gate.A) && _systems.ContainsKey(gate.B),
                $"Gate {gate.A} to {gate.B} is out of order or leads to an unknown system.");
        }

        foreach (var gate in Stargates)
        {
            Require(_systems.ContainsKey(gate.System) && _systems.ContainsKey(gate.Destination), $"A stargate from {gate.System} to {gate.Destination} is in or leads to an unknown system.");
        }

        foreach (var point in PointsOfInterest)
        {
            Require(_systems.ContainsKey(point.System), $"A point of interest is in unknown system {point.System}.");
        }
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }
}
