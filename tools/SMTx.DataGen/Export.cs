using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace SMTx.DataGen;

/// <summary>The parts of CCP's export that the map needs, in CCP's own form.</summary>
internal sealed record Export(
    string Release,
    int Build,
    IReadOnlyList<ExportRegion> Regions,
    IReadOnlyList<ExportConstellation> Constellations,
    IReadOnlyList<ExportSystem> Systems,
    IReadOnlyList<ExportStargate> Stargates,
    IReadOnlyList<ExportStation> Stations,
    IReadOnlyList<ExportStar> Stars,
    IReadOnlyList<ExportFaction> Factions)
{
    public static readonly string[] Tables = ["factions", "mapConstellations", "mapRegions", "mapSolarSystems", "mapStargates", "mapStars", "npcStations"];

    public static Export Load(string folder, string release, int build) => new(
        release,
        build,
        Read(folder, "mapRegions", TablesJson.Default.ExportRegion),
        Read(folder, "mapConstellations", TablesJson.Default.ExportConstellation),
        Read(folder, "mapSolarSystems", TablesJson.Default.ExportSystem),
        Read(folder, "mapStargates", TablesJson.Default.ExportStargate),
        Read(folder, "npcStations", TablesJson.Default.ExportStation),
        Read(folder, "mapStars", TablesJson.Default.ExportStar),
        Read(folder, "factions", TablesJson.Default.ExportFaction));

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

/// <summary>A name in every language of the export. One that is gone or new stops the build, so that the app can follow.</summary>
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
    [property: JsonRequired] ExportDestination Destination);

internal sealed record ExportStation([property: JsonRequired, JsonPropertyName("solarSystemID")] int System);

internal sealed record ExportStar(
    [property: JsonRequired, JsonPropertyName("solarSystemID")] int System,
    [property: JsonRequired, JsonPropertyName("typeID")] int Type);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ExportRegion))]
[JsonSerializable(typeof(ExportConstellation))]
[JsonSerializable(typeof(ExportSystem))]
[JsonSerializable(typeof(ExportStargate))]
[JsonSerializable(typeof(ExportStation))]
[JsonSerializable(typeof(ExportStar))]
[JsonSerializable(typeof(ExportFaction))]
internal sealed partial class TablesJson : JsonSerializerContext;
