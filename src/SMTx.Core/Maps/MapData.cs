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

/// <summary>How the Triglavian invasion of 2020 ended. Systems that were lost entirely are in Pochven, which is a region.</summary>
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

/// <summary>The export that the data was made from.</summary>
public sealed record MapDataSource(string Release, int Build);

/// <param name="Hidden">In the export, but not open to players. Left off the map.</param>
/// <param name="Faction">The empire or pirate faction that the region belongs to. Null where players rule.</param>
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

/// <summary>Two systems connected by stargates. Always in both directions; <see cref="A"/> has the lower ID.</summary>
public readonly record struct Gate(SystemId A, SystemId B);

/// <summary>One of the two ends of a gate connection, where kills happen.</summary>
/// <param name="Position">In metres from the star of its system.</param>
public readonly record struct Stargate(SystemId System, SystemId Destination, SpacePosition Position);

public sealed record Faction(FactionId Id, LocalizedName Name);

/// <summary>A station's operation, which determines its services.</summary>
/// <param name="Services">Services available to players, most distinctive first.</param>
public sealed record StationOperation(int Id, LocalizedName Name, ImmutableArray<LocalizedName> Services);

/// <summary>
/// An NPC station. Its name is put together the way EVE does it, because storing every name in every language would take megabytes.
/// </summary>
/// <param name="Planet">The planet's number, counted from the star. 0 if the station is not at a planet.</param>
/// <param name="Moon">The moon's number, counted from the planet. 0 if the station is at the planet itself.</param>
/// <param name="SaysOperation">The name ends with the station's operation.</param>
/// <param name="Place">The planet and moon, if they have names of their own.</param>
public sealed record NpcStation(int Id, SystemId System, int Planet, int Moon, LocalizedName Owner, StationOperation Operation, bool SaysOperation = true, LocalizedName? Place = null)
{
    // As CCP writes it in moon names. German and Russian use the English word.
    private static readonly LocalizedName MoonWord = new("Moon", new(Spanish: "Luna", French: "Lune", Japanese: "衛星", Korean: "위성", Chinese: "卫星"));

    public string NameIn(NameLanguage language, LocalizedName system)
    {
        string place = Place?.In(language)
            ?? system.In(language) + (Planet > 0 ? $" {Roman(Planet)}" : "") + (Moon > 0 ? $" - {MoonWord.In(language)} {Moon}" : "");
        return $"{place} - {Owner.In(language)}{(SaysOperation ? $" {Operation.Name.In(language)}" : "")}";
    }

    private static string Roman(int number)
    {
        string text = "";
        foreach (var (value, letters) in new[] { (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") })
        {
            for (; number >= value; number -= value)
            {
                text += letters;
            }
        }

        return text;
    }
}

public sealed record PointOfInterest(SystemId System, PointOfInterestKind Kind, LocalizedName Description);

/// <summary>One of the two wars between empires. Its systems are fixed: only who holds them changes from day to day.</summary>
public enum Warzone
{
    CaldariGallente,
    AmarrMinmatar,
}

/// <summary>A system's place on the map of a warzone.</summary>
/// <param name="Area">
/// The corners of the system's own area, clockwise on the screen. Neighbours share corners. Empty for a system that is only near the warzone.
/// </param>
public sealed record WarzonePlace(SystemId System, PlanePosition Place, ImmutableArray<PlanePosition> Area)
{
    /// <summary>The two militias fight over this system.</summary>
    public bool IsInside => !Area.IsEmpty;
}

/// <summary>A warzone as drawn on EVE's website, with the systems around it.</summary>
public sealed record WarzoneMap(Warzone Zone, ImmutableArray<WarzonePlace> Places);

/// <summary>Everything about New Eden that does not change while the app runs.</summary>
public sealed class MapData
{
    private readonly FrozenDictionary<RegionId, Region> _regions;
    private readonly FrozenDictionary<ConstellationId, Constellation> _constellations;
    private readonly FrozenDictionary<SystemId, SolarSystem> _systems;
    private readonly FrozenDictionary<FactionId, Faction> _factions;
    private readonly ILookup<SystemId, Stargate> _stargates;
    private readonly ILookup<SystemId, NpcStation> _stations;
    private readonly FrozenDictionary<long, NpcStation> _stationsById;

    public MapData(
        MapDataSource source,
        IEnumerable<Region> regions,
        IEnumerable<Constellation> constellations,
        IEnumerable<SolarSystem> systems,
        IEnumerable<Gate> gates,
        IEnumerable<PointOfInterest> pointsOfInterest,
        IEnumerable<Stargate>? stargates = null,
        IEnumerable<Faction>? factions = null,
        IEnumerable<NpcStation>? stations = null,
        IEnumerable<WarzoneMap>? warzones = null)
    {
        Source = source;
        Regions = [.. regions];
        Constellations = [.. constellations];
        Systems = [.. systems];
        Gates = [.. gates];
        PointsOfInterest = [.. pointsOfInterest];
        Stargates = [.. stargates ?? []];
        Factions = [.. factions ?? []];
        Stations = [.. stations ?? []];
        Warzones = [.. warzones ?? []];

        _regions = Regions.ToFrozenDictionary(region => region.Id);
        _constellations = Constellations.ToFrozenDictionary(constellation => constellation.Id);
        _systems = Systems.ToFrozenDictionary(system => system.Id);
        _factions = Factions.ToFrozenDictionary(faction => faction.Id);
        _stargates = Stargates.ToLookup(gate => gate.System);
        _stations = Stations.ToLookup(station => station.System);
        _stationsById = Stations.ToFrozenDictionary(station => (long)station.Id);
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

    public ImmutableArray<NpcStation> Stations { get; }

    public ImmutableArray<WarzoneMap> Warzones { get; }

    public Region this[RegionId id] => _regions[id];

    public Constellation this[ConstellationId id] => _constellations[id];

    public SolarSystem this[SystemId id] => _systems[id];

    /// <summary>The systems one gate away, sorted by name.</summary>
    public IEnumerable<SolarSystem> NeighboursOf(SystemId id) => Gates
        .Where(gate => gate.A == id || gate.B == id)
        .Select(gate => _systems[gate.A == id ? gate.B : gate.A])
        .OrderBy(system => system.Name.English, StringComparer.Ordinal);

    public WarzoneMap? Find(Warzone zone) => Warzones.FirstOrDefault(map => map.Zone == zone);

    public SolarSystem? Find(SystemId id) => _systems.GetValueOrDefault(id);

    public Constellation? Find(ConstellationId id) => _constellations.GetValueOrDefault(id);

    public Faction? Find(FactionId id) => _factions.GetValueOrDefault(id);

    public IEnumerable<Stargate> StargatesIn(SystemId id) => _stargates[id];

    /// <summary>A system's stations, from the star outwards.</summary>
    public IEnumerable<NpcStation> StationsIn(SystemId id) => _stations[id].OrderBy(station => station.Planet).ThenBy(station => station.Moon).ThenBy(station => station.Id);

    /// <summary>A station by its ID. Null for player structures, among others.</summary>
    public NpcStation? FindStation(long id) => _stationsById.GetValueOrDefault(id);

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

        foreach (var station in Stations)
        {
            Require(_systems.ContainsKey(station.System), $"Station {station.Id} is in unknown system {station.System}.");
        }

        foreach (var place in Warzones.SelectMany(map => map.Places))
        {
            Require(_systems.ContainsKey(place.System) && place.Area.Length is 0 or > 2, $"The map of a warzone has unknown system {place.System}, or an area without corners.");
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
