using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace SMTx.Core.Maps;

/// <summary>
/// Reads and writes the map data that ships with the app (decision 0007). It is JSON with one record on each line, so that
/// a new export shows up in git as the systems that changed.
/// </summary>
public static class MapDataFile
{
    /// <summary>Goes up when an older app could no longer read the file correctly.</summary>
    public const int FormatVersion = 1;

    public static MapData Read(Stream stream)
    {
        var file = JsonSerializer.Deserialize(stream, MapDataJson.Default.FileRecord)
            ?? throw new InvalidDataException("The map data is empty.");
        if (file.Format != FormatVersion)
        {
            throw new InvalidDataException($"The map data has format {file.Format}, but this version of SMTx reads format {FormatVersion}.");
        }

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
            (file.Factions ?? []).Select(f => new Faction(new(f.Id), new(f.Name, f.Names))));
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
            .Select(f => new FactionRecord(f.Id.Value, f.Name.English, f.Name.Others)), MapDataJson.Readable.FactionRecord);
        WriteList(writer, "pointsOfInterest", data.PointsOfInterest.OrderBy(p => p.System.Value).ThenBy(p => p.Description.English, StringComparer.Ordinal)
            .Select(p => new PointRecord(p.System.Value, p.Kind, p.Description.English, p.Description.Others)), MapDataJson.Readable.PointRecord, last: true);
        writer.WriteLine("}");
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
    double[][]? Stargates = null, FactionRecord[]? Factions = null);

internal sealed record FactionRecord(int Id, string Name, Translations? Names);

internal sealed record RegionRecord(int Id, string Name, Translations? Names, bool Hidden, string? Faction, Translations? FactionNames);

internal sealed record ConstellationRecord(int Id, string Name, Translations? Names, int Region);

internal sealed record SystemRecord(
    int Id, string Name, Translations? Names, int Constellation, int Region, double Security, double[] Position, double[] Schematic,
    int Stations, bool Ice, bool Observatory, bool JoveGate, bool BlueStar, InvasionOutcome Invasion, double Radius);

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
[JsonSerializable(typeof(FactionRecord))]
[JsonSerializable(typeof(double[]))]
[JsonSerializable(typeof(string))]
internal sealed partial class MapDataJson : JsonSerializerContext
{
    /// <summary>Names stay readable in the file instead of turning into \u escapes.</summary>
    public static MapDataJson Readable =>
        field ??= new(new JsonSerializerOptions(Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
