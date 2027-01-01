using System.Collections.Immutable;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using SMTx.Core.Maps;

namespace SMTx.Core.Ships;

/// <summary>The game's type ID for a ship, or for something else that can be destroyed.</summary>
public readonly record struct ShipId(int Value);

/// <param name="Class">The kind of ship, such as "Heavy Interdiction Cruiser".</param>
/// <param name="Nicknames">What players call the ship in chat.</param>
/// <param name="Icon">The name of the ship's icon in the game's overview. Null if nobody has looked it up yet.</param>
public sealed record Ship(ShipId Id, LocalizedName Name, LocalizedName Class, ImmutableArray<string> Nicknames, string? Icon = null);

/// <summary>Every ship that players can encounter, for recognising ship names in chat. Shipped as <c>data/ships.json</c>, made like the map data.</summary>
/// <param name="Smartbombs">The type IDs of the weapons that hit everything around a ship.</param>
/// <param name="Others">
/// Other things that can be lost in a kill, such as structures and fighters. Kept separate from the ships, because their names in chat do not mean that
/// somebody is flying one.
/// </param>
public sealed record ShipData(MapDataSource Source, ImmutableArray<Ship> Ships, ImmutableArray<int> Smartbombs, ImmutableArray<Ship> Others)
{
    /// <summary>Increased when older apps could no longer read the file correctly.</summary>
    public const int FormatVersion = 1;

    public static ShipData Read(Stream stream)
    {
        var file = JsonSerializer.Deserialize(stream, ShipDataJson.Default.ShipFile) ?? throw new InvalidDataException("The ship data is empty.");
        if (file.Format != FormatVersion)
        {
            throw new InvalidDataException($"The ship data has format {file.Format}, but this version of SMTx reads format {FormatVersion}.");
        }

        var classes = file.Classes.ToDictionary(c => c.Id, c => new LocalizedName(c.Name, c.Names));
        return new ShipData(new(file.Release, file.Build), [.. file.Ships.Select(Made)], [.. file.Smartbombs ?? []], [.. (file.Others ?? []).Select(Made)]);

        Ship Made(ShipRecord s) => new(new(s.Id), new(s.Name, s.Names), classes[s.Class], [.. s.Nicknames ?? []], s.Icon);
    }

    /// <summary>Writes one record per line, so that git shows which ships changed.</summary>
    public void Write(Stream stream)
    {
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true) { NewLine = "\n" };
        var classes = Ships.Concat(Others).Select(ship => ship.Class).DistinctBy(name => name.English).OrderBy(name => name.English, StringComparer.Ordinal).Select((name, i) => (Name: name, Id: i + 1)).ToArray();
        var numbers = classes.ToDictionary(c => c.Name.English, c => c.Id);
        writer.WriteLine(FormattableString.Invariant($"{{\"format\":{FormatVersion},\"release\":\"{Source.Release}\",\"build\":{Source.Build},"));
        writer.WriteLine("\"classes\":[");
        writer.WriteLine(string.Join(",\n", classes.Select(c => JsonSerializer.Serialize(new(c.Id, c.Name.English, c.Name.Others), ShipDataJson.Readable.ClassRecord))));
        writer.WriteLine($"],\n\"smartbombs\":[{string.Join(',', Smartbombs.Order())}],\n\"ships\":[");
        writer.WriteLine(Lines(Ships));
        writer.WriteLine("],\n\"others\":[");
        writer.WriteLine(Lines(Others));
        writer.WriteLine("]}");

        string Lines(ImmutableArray<Ship> ships) => string.Join(",\n", ships.OrderBy(ship => ship.Id.Value)
            .Select(s => JsonSerializer.Serialize(new(s.Id.Value, s.Name.English, s.Name.Others, numbers[s.Class.English], s.Nicknames.IsEmpty ? null : [.. s.Nicknames], s.Icon), ShipDataJson.Readable.ShipRecord)));
    }
}

internal sealed record ShipFile(int Format, string Release, int Build, ClassRecord[] Classes, int[]? Smartbombs, ShipRecord[] Ships, ShipRecord[]? Others);

internal sealed record ClassRecord(int Id, string Name, Translations? Names);

internal sealed record ShipRecord(int Id, string Name, Translations? Names, int Class, string[]? Nicknames, string? Icon);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(ShipFile))]
[JsonSerializable(typeof(ClassRecord))]
[JsonSerializable(typeof(ShipRecord))]
internal sealed partial class ShipDataJson : JsonSerializerContext
{
    public static ShipDataJson Readable =>
        field ??= new(new JsonSerializerOptions(Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
