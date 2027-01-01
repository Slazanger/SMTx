using System.Collections.Immutable;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace SMTx.Core.Maps;

/// <summary>
/// Reads and writes the map data that ships with the app (decision 0007). It is JSON with one record per line, so that
/// a new export shows up in git as the systems that changed.
/// </summary>
public static class MapDataFile
{
    /// <summary>Increased when older apps could no longer read the file correctly.</summary>
    public const int FormatVersion = 1;

    public static MapData Read(Stream stream)
    {
        var file = JsonSerializer.Deserialize(stream, MapDataJson.Default.FileRecord)
            ?? throw new InvalidDataException("The map data is empty.");
        if (file.Format != FormatVersion)
        {
            throw new InvalidDataException($"The map data has format {file.Format}, but this version of SMTx reads format {FormatVersion}.");
        }

        var owners = (file.StationOwners ?? []).ToDictionary(o => o.Id, o => new LocalizedName(o.Name, o.Names));
        var services = (file.StationServices ?? []).ToDictionary(s => s.Id, s => new LocalizedName(s.Name, s.Names));
        var operations = (file.StationOperations ?? []).ToDictionary(o => o.Id, o => new StationOperation(o.Id, new(o.Name, o.Names), [.. (o.Services ?? []).Select(id => Named(services, id))]));
        var places = (file.StationPlaces ?? []).ToDictionary(p => p.Id, p => (LocalizedName?)new LocalizedName(p.Name, p.Names));
        return new MapData(
            new MapDataSource(file.Release, file.Build),
            file.Regions.Select(r => new Region(new(r.Id), new(r.Name, r.Names), r.Hidden, r.Faction is null ? null : new(r.Faction, r.FactionNames))),
            file.Constellations.Select(c => new Constellation(new(c.Id), new(c.Name, c.Names), new(c.Region))),
            file.Systems.Select(s => new SolarSystem(
                new(s.Id), new(s.Name, s.Names), new(s.Constellation), new(s.Region), new(s.Security),
                new(At(s.Position, 0, 3), At(s.Position, 1, 3), At(s.Position, 2, 3)),
                new(At(s.Schematic, 0, 2), At(s.Schematic, 1, 2)),
                s.Stations,
                (s.Ice ? SystemFeatures.IceBelt : 0) | (s.Observatory ? SystemFeatures.JoveObservatory : 0) | (s.JoveGate ? SystemFeatures.JoveGate : 0)
                    | (s.BlueStar ? SystemFeatures.BlueStar : 0),
                s.Invasion, s.Radius)),
            file.Gates.Select(g => new Gate(new((int)At(g, 0, 2)), new((int)At(g, 1, 2)))),
            file.PointsOfInterest.Select(p => new PointOfInterest(new(p.System), p.Kind, new(p.Text, p.Texts))),
            (file.Stargates ?? []).Select(g => new Stargate(new((int)At(g, 0, 5)), new((int)At(g, 1, 5)), new(At(g, 2, 5), At(g, 3, 5), At(g, 4, 5)))),
            (file.Factions ?? []).Select(f => new Faction(new(f.Id), new(f.Name, f.Names))),
            (file.Stations ?? []).Select(s => s.Length == 7 ? new NpcStation(s[0], new(s[1]), s[2], s[3], Named(owners, s[4]), Named(operations, s[5]), s[6] != 0, places.GetValueOrDefault(s[0]))
                : throw new InvalidDataException($"Expected 7 numbers but found {s.Length}.")),
            (file.Warzones ?? []).GroupBy(p => p.Zone).Select(zone => new WarzoneMap(zone.Key, [.. zone.Select(p => new WarzonePlace(new(p.System), new(At(p.Place, 0, 2), At(p.Place, 1, 2)), Corners(p.Area ?? [])))])));

        static ImmutableArray<PlanePosition> Corners(double[] area) =>
            area.Length % 2 == 0 ? [.. area.Chunk(2).Select(corner => new PlanePosition(corner[0], corner[1]))] : throw new InvalidDataException("The area of a system lacks a number.");

        static T Named<T>(Dictionary<int, T> names, int id) => names.TryGetValue(id, out var name) ? name : throw new InvalidDataException($"A station needs the name {id}, which is missing.");
    }

    public static void Write(Stream stream, MapData data)
    {
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true) { NewLine = "\n" };
        writer.Write($"{{\"format\":{FormatVersion},\"release\":{JsonSerializer.Serialize(data.Source.Release, MapDataJson.Readable.String)},");
        writer.WriteLine(FormattableString.Invariant($"\"build\":{data.Source.Build},"));
        WriteList(writer, "regions", data.Regions.OrderBy(r => r.Id.Value)
            .Select(r => new RegionRecord(r.Id.Value, r.Name.English, r.Name.Others, r.Hidden, r.Faction?.English, r.Faction?.Others)), MapDataJson.Readable.RegionRecord);
        WriteList(writer, "constellations", data.Constellations.OrderBy(c => c.Id.Value)
            .Select(c => new ConstellationRecord(c.Id.Value, c.Name.English, c.Name.Others, c.Region.Value)), MapDataJson.Readable.ConstellationRecord);
        WriteList(writer, "systems", data.Systems.OrderBy(s => s.Id.Value)
            .Select(s => new SystemRecord(
                s.Id.Value, s.Name.English, s.Name.Others, s.Constellation.Value, s.Region.Value, s.Security.Exact,
                [s.Position.X, s.Position.Y, s.Position.Z], [s.Schematic.X, s.Schematic.Y], s.NpcStations,
                s.Features.HasFlag(SystemFeatures.IceBelt), s.Features.HasFlag(SystemFeatures.JoveObservatory),
                s.Features.HasFlag(SystemFeatures.JoveGate), s.Features.HasFlag(SystemFeatures.BlueStar), s.Invasion, s.RadiusAu)), MapDataJson.Readable.SystemRecord);
        WriteList(writer, "gates", data.Gates.OrderBy(g => g.A.Value).ThenBy(g => g.B.Value)
            .Select(g => new double[] { g.A.Value, g.B.Value }), MapDataJson.Readable.DoubleArray);
        WriteList(writer, "stargates", data.Stargates.OrderBy(g => g.System.Value).ThenBy(g => g.Destination.Value)
            .Select(g => new double[] { g.System.Value, g.Destination.Value, g.Position.X, g.Position.Y, g.Position.Z }), MapDataJson.Readable.DoubleArray);
        WriteList(writer, "factions", data.Factions.OrderBy(f => f.Id.Value)
            .Select(f => new NameRecord(f.Id.Value, f.Name.English, f.Name.Others)), MapDataJson.Readable.NameRecord);
        // Each name is stored once: owners and services get numbers of their own here.
        var owners = Numbered(data.Stations.Select(s => s.Owner).Distinct().OrderBy(name => name.English, StringComparer.Ordinal));
        var operations = data.Stations.Select(s => s.Operation).DistinctBy(o => o.Id).OrderBy(o => o.Id).ToList();
        var services = Numbered(operations.SelectMany(o => o.Services).Distinct().OrderBy(name => name.English, StringComparer.Ordinal));
        WriteList(writer, "stationOwners", owners.Select(o => new NameRecord(o.Value, o.Key.English, o.Key.Others)), MapDataJson.Readable.NameRecord);
        WriteList(writer, "stationServices", services.Select(s => new NameRecord(s.Value, s.Key.English, s.Key.Others)), MapDataJson.Readable.NameRecord);
        WriteList(writer, "stationOperations", operations.Select(o => new OperationRecord(o.Id, o.Name.English, o.Name.Others, [.. o.Services.Select(name => services[name])])), MapDataJson.Readable.OperationRecord);
        WriteList(writer, "stationPlaces", data.Stations.Where(s => s.Place is not null).OrderBy(s => s.Id)
            .Select(s => new NameRecord(s.Id, s.Place!.Value.English, s.Place.Value.Others)), MapDataJson.Readable.NameRecord);
        WriteList(writer, "stations", data.Stations.OrderBy(s => s.Id)
            .Select(s => new[] { s.Id, s.System.Value, s.Planet, s.Moon, owners[s.Owner], s.Operation.Id, s.SaysOperation ? 1 : 0 }), MapDataJson.Readable.Int32Array);
        WriteList(writer, "warzones", data.Warzones.OrderBy(w => w.Zone).SelectMany(w => w.Places.OrderBy(p => p.System.Value)
            .Select(p => new WarzoneRecord(p.System.Value, w.Zone, [p.Place.X, p.Place.Y], p.IsInside ? [.. p.Area.SelectMany(corner => new[] { corner.X, corner.Y })] : null))), MapDataJson.Readable.WarzoneRecord);
        WriteList(writer, "pointsOfInterest", data.PointsOfInterest.OrderBy(p => p.System.Value).ThenBy(p => p.Description.English, StringComparer.Ordinal)
            .Select(p => new PointRecord(p.System.Value, p.Kind, p.Description.English, p.Description.Others)), MapDataJson.Readable.PointRecord, last: true);
        writer.WriteLine("}");
    }

    private static OrderedDictionary<LocalizedName, int> Numbered(IEnumerable<LocalizedName> names)
    {
        var numbers = new OrderedDictionary<LocalizedName, int>();
        foreach (var name in names)
        {
            numbers.Add(name, numbers.Count + 1);
        }

        return numbers;
    }

    private static void WriteList<T>(StreamWriter writer, string name, IEnumerable<T> records, JsonTypeInfo<T> type, bool last = false)
    {
        writer.WriteLine($"\"{name}\":[");
        string separator = "";
        foreach (var record in records)
        {
            writer.Write(separator);
            writer.Write(JsonSerializer.Serialize(record, type));
            separator = ",\n";
        }

        writer.WriteLine(last ? "\n]" : "\n],");
    }

    private static double At(double[] values, int index, int count) =>
        values.Length == count ? values[index] : throw new InvalidDataException($"Expected {count} numbers but found {values.Length}.");
}

internal sealed record FileRecord(
    int Format, string Release, int Build,
    RegionRecord[] Regions, ConstellationRecord[] Constellations, SystemRecord[] Systems, double[][] Gates, PointRecord[] PointsOfInterest,
    double[][]? Stargates = null, NameRecord[]? Factions = null,
    NameRecord[]? StationOwners = null, NameRecord[]? StationServices = null, OperationRecord[]? StationOperations = null, NameRecord[]? StationPlaces = null, int[][]? Stations = null,
    WarzoneRecord[]? Warzones = null);

internal sealed record OperationRecord(int Id, string Name, Translations? Names, int[]? Services);

/// <summary>A faction, a service, or part of a station name.</summary>
internal sealed record NameRecord(int Id, string Name, Translations? Names);

internal sealed record RegionRecord(int Id, string Name, Translations? Names, bool Hidden, string? Faction, Translations? FactionNames);

internal sealed record ConstellationRecord(int Id, string Name, Translations? Names, int Region);

internal sealed record SystemRecord(
    int Id, string Name, Translations? Names, int Constellation, int Region, double Security, double[] Position, double[] Schematic,
    int Stations, bool Ice, bool Observatory, bool JoveGate, bool BlueStar, InvasionOutcome Invasion, double Radius);

/// <param name="Area">X and Y of each corner. Null for a system that is only near the warzone.</param>
internal sealed record WarzoneRecord(int System, Warzone Zone, double[] Place, double[]? Area);

internal sealed record PointRecord(int System, PointOfInterestKind Kind, string Text, Translations? Texts);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(FileRecord))]
[JsonSerializable(typeof(RegionRecord))]
[JsonSerializable(typeof(ConstellationRecord))]
[JsonSerializable(typeof(SystemRecord))]
[JsonSerializable(typeof(PointRecord))]
[JsonSerializable(typeof(NameRecord))]
[JsonSerializable(typeof(WarzoneRecord))]
[JsonSerializable(typeof(double[]))]
[JsonSerializable(typeof(OperationRecord))]
[JsonSerializable(typeof(int[]))]
[JsonSerializable(typeof(string))]
internal sealed partial class MapDataJson : JsonSerializerContext
{
    /// <summary>Keeps names readable in the file instead of writing them as \u escapes.</summary>
    public static MapDataJson Readable =>
        field ??= new(new JsonSerializerOptions(Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
