using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace SMTx.DataGen;

/// <summary>The parts of CCP's export that the map needs, in CCP's own format.</summary>
internal sealed record Export(
    string Release,
    int Build,
    IReadOnlyList<ExportRegion> Regions,
    IReadOnlyList<ExportConstellation> Constellations,
    IReadOnlyList<ExportSystem> Systems,
    IReadOnlyList<ExportStargate> Stargates,
    IReadOnlyList<ExportStation> Stations,
    IReadOnlyList<ExportStar> Stars,
    IReadOnlyList<ExportFaction> Factions,
    IReadOnlyList<ExportGroup> Groups,
    IReadOnlyList<ExportType> Types,
    IReadOnlyList<ExportCorporation> Corporations,
    IReadOnlyList<ExportOperation> Operations,
    IReadOnlyList<ExportService> Services,
    IReadOnlyList<ExportDogma> Dogma)
{
    public static readonly string[] Tables = ["factions", "groups", "mapConstellations", "mapRegions", "mapSolarSystems", "mapStargates", "mapStars", "npcCorporations", "npcStations", "stationOperations", "stationServices", "typeDogma", "types"];

    public static Export Load(string folder, string release, int build) => new(
        release,
        build,
        Read(folder, "mapRegions", TablesJson.Default.ExportRegion),
        Read(folder, "mapConstellations", TablesJson.Default.ExportConstellation),
        Read(folder, "mapSolarSystems", TablesJson.Default.ExportSystem),
        Read(folder, "mapStargates", TablesJson.Default.ExportStargate),
        Read(folder, "npcStations", TablesJson.Default.ExportStation),
        Read(folder, "mapStars", TablesJson.Default.ExportStar),
        Read(folder, "factions", TablesJson.Default.ExportFaction),
        Read(folder, "groups", TablesJson.Default.ExportGroup),
        Read(folder, "types", TablesJson.Default.ExportType),
        Read(folder, "npcCorporations", TablesJson.Default.ExportCorporation),
        Read(folder, "stationOperations", TablesJson.Default.ExportOperation),
        Read(folder, "stationServices", TablesJson.Default.ExportService),
        Read(folder, "typeDogma", TablesJson.Default.ExportDogma));

    private static List<T> Read<T>(string folder, string table, JsonTypeInfo<T> type)
    {
        var records = new List<T>();
        foreach (string line in File.ReadLines(Path.Combine(folder, table + ".jsonl")))
        {
            try
            {
                records.Add(JsonSerializer.Deserialize(line, type)!);
            }
            catch (JsonException error)
            {
                throw new DataGenException($"{table}, line {records.Count + 1}: {error.Message} CCP may have changed the format.");
            }
        }

        return records;
    }
}

/// <summary>A name in every language of the export. A missing or new language stops the build, so that the app can be updated to match.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record ExportName(
    [property: JsonRequired] string En,
    [property: JsonRequired] string? De = null,
    [property: JsonRequired] string? Es = null,
    [property: JsonRequired] string? Fr = null,
    [property: JsonRequired] string? Ja = null,
    [property: JsonRequired] string? Ko = null,
    [property: JsonRequired] string? Ru = null,
    [property: JsonRequired] string? Zh = null);

internal sealed record ExportPoint3([property: JsonRequired] double X, [property: JsonRequired] double Y, [property: JsonRequired] double Z);

internal sealed record ExportPoint2([property: JsonRequired] double X, [property: JsonRequired] double Y);

internal sealed record ExportRegion(
    [property: JsonRequired, JsonPropertyName("regionID")] int Id,
    [property: JsonRequired] ExportName Name,
    [property: JsonPropertyName("factionID")] int? Faction = null);

internal sealed record ExportFaction([property: JsonRequired, JsonPropertyName("factionID")] int Id, [property: JsonRequired] ExportName Name);

internal sealed record ExportConstellation(
    [property: JsonRequired, JsonPropertyName("constellationID")] int Id,
    [property: JsonRequired, JsonPropertyName("regionID")] int Region,
    [property: JsonRequired] ExportName Name);

internal sealed record ExportSystem(
    [property: JsonRequired, JsonPropertyName("solarSystemID")] int Id,
    [property: JsonRequired, JsonPropertyName("constellationID")] int Constellation,
    [property: JsonRequired, JsonPropertyName("regionID")] int Region,
    [property: JsonRequired] ExportName Name,
    [property: JsonRequired] double SecurityStatus,
    [property: JsonRequired] ExportPoint3 Position,
    [property: JsonRequired] double Radius,
    [property: JsonPropertyName("position2D")] ExportPoint2? Position2D = null);

internal sealed record ExportDestination([property: JsonRequired, JsonPropertyName("solarSystemID")] int System);

internal sealed record ExportStargate(
    [property: JsonRequired, JsonPropertyName("solarSystemID")] int System,
    [property: JsonRequired] ExportDestination Destination,
    [property: JsonRequired] ExportPoint3 Position);

/// <param name="Orbit">The planet or moon that the station orbits.</param>
/// <param name="Planet">The planet's number, counted from the star.</param>
/// <param name="Moon">The moon's number, counted from the planet.</param>
internal sealed record ExportStation(
    [property: JsonRequired, JsonPropertyName("stationID")] int Id,
    [property: JsonRequired, JsonPropertyName("solarSystemID")] int System,
    [property: JsonRequired, JsonPropertyName("ownerID")] int Owner,
    [property: JsonRequired, JsonPropertyName("operationID")] int Operation,
    [property: JsonRequired] bool UseOperationName,
    [property: JsonRequired, JsonPropertyName("orbitID")] int Orbit,
    [property: JsonPropertyName("celestialIndex")] int? Planet = null,
    [property: JsonPropertyName("orbitIndex")] int? Moon = null);

internal sealed record ExportCorporation([property: JsonRequired, JsonPropertyName("corporationID")] int Id, [property: JsonRequired] ExportName Name);

/// <param name="Services">The services of a station with this operation. Some exist only in the export.</param>
internal sealed record ExportOperation(
    [property: JsonRequired, JsonPropertyName("operationID")] int Id,
    [property: JsonRequired, JsonPropertyName("operationName")] ExportTypeName Name,
    IReadOnlyList<int>? Services = null);

internal sealed record ExportService([property: JsonRequired, JsonPropertyName("serviceID")] int Id, [property: JsonRequired, JsonPropertyName("serviceName")] ExportTypeName Name);

internal sealed record ExportStar(
    [property: JsonRequired, JsonPropertyName("solarSystemID")] int System,
    [property: JsonRequired, JsonPropertyName("typeID")] int Type);

/// <summary>The name of a type, a group, or a station's operation or service. Many are only available in some languages.</summary>
internal sealed record ExportTypeName(
    [property: JsonRequired] string En, string? De = null, string? Es = null, string? Fr = null, string? Ja = null, string? Ko = null, string? Ru = null, string? Zh = null);

/// <summary>A group of types, such as frigates. The category tells whether they are ships.</summary>
internal sealed record ExportGroup(
    [property: JsonRequired, JsonPropertyName("groupID")] int Id,
    [property: JsonRequired, JsonPropertyName("categoryID")] int Category,
    [property: JsonRequired] ExportTypeName Name);

internal sealed record ExportType(
    [property: JsonRequired, JsonPropertyName("typeID")] int Id,
    [property: JsonRequired, JsonPropertyName("groupID")] int Group,
    [property: JsonRequired] ExportTypeName Name,
    [property: JsonRequired] bool Published);

/// <summary>The numeric attributes of a type, such as the slot of an implant.</summary>
internal sealed record ExportDogma(
    [property: JsonRequired, JsonPropertyName("typeID")] int Type,
    [property: JsonPropertyName("dogmaAttributes")] IReadOnlyList<ExportAttribute>? Attributes = null);

internal sealed record ExportAttribute([property: JsonRequired, JsonPropertyName("attributeID")] int Id, [property: JsonRequired] double Value);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ExportRegion))]
[JsonSerializable(typeof(ExportConstellation))]
[JsonSerializable(typeof(ExportSystem))]
[JsonSerializable(typeof(ExportStargate))]
[JsonSerializable(typeof(ExportStation))]
[JsonSerializable(typeof(ExportStar))]
[JsonSerializable(typeof(ExportFaction))]
[JsonSerializable(typeof(ExportGroup))]
[JsonSerializable(typeof(ExportType))]
[JsonSerializable(typeof(ExportCorporation))]
[JsonSerializable(typeof(ExportOperation))]
[JsonSerializable(typeof(ExportService))]
[JsonSerializable(typeof(ExportDogma))]
internal sealed partial class TablesJson : JsonSerializerContext;
