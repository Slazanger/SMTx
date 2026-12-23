using System.Collections.Immutable;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using SMTx.Core.Maps;

namespace SMTx.Core.Ships;

/// <summary>The game's type ID of a ship.</summary>
public readonly record struct ShipId(int Value);

/// <param name="Class">What kind of ship it is, such as "Heavy Interdiction Cruiser".</param>
/// <param name="Nicknames">What players call it in chat.</param>
public sealed record Ship(ShipId Id, LocalizedName Name, LocalizedName Class, ImmutableArray<string> Nicknames);

/// <summary>Every ship that players can meet, for recognising their names in chat. Shipped as <c>data/ships.json</c>, made like the map data.</summary>
/// <param name="Smartbombs">The type IDs of the weapons that hit everything around a ship.</param>
public sealed record ShipData(MapDataSource Source, ImmutableArray<Ship> Ships, ImmutableArray<int> Smartbombs)
{
    /// <summary>Goes up when an older app could no longer read the file correctly.</summary>
    public const int FormatVersion = 1;

    public static ShipData Read(Stream stream)
    {
        var file = JsonSerializer.Deserialize(stream, ShipDataJson.Default.ShipFile) ?? throw new InvalidDataException("The ship data is empty.");
        if (file.Format != FormatVersion)
        {
            throw new InvalidDataException($"The ship data has format {file.Format}, but this version of SMTx reads format {FormatVersion}.");
        }

        var classes = file.Classes.ToDictionary(c => c.Id, c => new LocalizedName(c.Name, c.Names));
        return new ShipData(new(file.Release, file.Build), [.. file.Ships.Select(s => new Ship(new(s.Id), new(s.Name, s.Names), classes[s.Class], [.. s.Nicknames ?? []]))], [.. file.Smartbombs ?? []]);
    }

    /// <summary>One record on each line, so that git shows which ships changed.</summary>
    public void Write(Stream stream)
    {
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true) { NewLine = "\n" };
        var classes = Ships.Select(ship => ship.Class).DistinctBy(name => name.English).OrderBy(name => name.English, StringComparer.Ordinal).Select((name, i) => (Name: name, Id: i + 1)).ToArray();
        var numbers = classes.ToDictionary(c => c.Name.English, c => c.Id);
        writer.WriteLine(FormattableString.Invariant($"{{\"format\":{FormatVersion},\"release\":\"{Source.Release}\",\"build\":{Source.Build},"));
        writer.WriteLine("\"classes\":[");
        writer.WriteLine(string.Join(",\n", classes.Select(c => JsonSerializer.Serialize(new(c.Id, c.Name.English, c.Name.Others), ShipDataJson.Readable.ClassRecord))));
        writer.WriteLine($"],\n\"smartbombs\":[{string.Join(',', Smartbombs.Order())}],\n\"ships\":[");
        writer.WriteLine(string.Join(",\n", Ships.OrderBy(ship => ship.Id.Value)
            .Select(s => JsonSerializer.Serialize(new(s.Id.Value, s.Name.English, s.Name.Others, numbers[s.Class.English], s.Nicknames.IsEmpty ? null : [.. s.Nicknames]), ShipDataJson.Readable.ShipRecord))));
        writer.WriteLine("]}");
    }
}

internal sealed record ShipFile(int Format, string Release, int Build, ClassRecord[] Classes, int[]? Smartbombs, ShipRecord[] Ships);

internal sealed record ClassRecord(int Id, string Name, Translations? Names);

internal sealed record ShipRecord(int Id, string Name, Translations? Names, int Class, string[]? Nicknames);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(ShipFile))]
[JsonSerializable(typeof(ClassRecord))]
[JsonSerializable(typeof(ShipRecord))]
internal sealed partial class ShipDataJson : JsonSerializerContext
{
    public static ShipDataJson Readable =>
        field ??= new(new JsonSerializerOptions(Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
