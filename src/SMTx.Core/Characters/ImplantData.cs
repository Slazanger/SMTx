using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using SMTx.Core.Maps;

namespace SMTx.Core.Characters;

/// <param name="Slot">The implant's slot. Players know slots 1 to <see cref="ImplantData.Slots"/>.
/// A few special implants have a higher number that the game does not show.</param>
public sealed record Implant(ImplantId Id, LocalizedName Name, int Slot);

/// <summary>Every implant by its ID. Shipped as <c>data/implants.json</c>, which is generated like the map data.</summary>
public sealed class ImplantData(MapDataSource source, IEnumerable<Implant> implants)
{
    /// <summary>Increased when older versions of the app would no longer read the file correctly.</summary>
    public const int FormatVersion = 1;

    public const int Slots = 10;

    private readonly FrozenDictionary<ImplantId, Implant> _implants = implants.ToFrozenDictionary(implant => implant.Id);

    public MapDataSource Source => source;

    public ImmutableArray<Implant> All => _implants.Values;

    public Implant? Find(ImplantId id) => _implants.GetValueOrDefault(id);

    public static ImplantData Read(Stream stream)
    {
        var file = JsonSerializer.Deserialize(stream, ImplantDataJson.Default.ImplantFile) ?? throw new InvalidDataException("The implant data is empty.");
        return file.Format == FormatVersion
            ? new ImplantData(new(file.Release, file.Build), file.Implants.Select(i => new Implant(new(i.Id), new(i.Name, i.Names), i.Slot)))
            : throw new InvalidDataException($"The implant data has format {file.Format}, but this version of SMTx reads format {FormatVersion}.");
    }

    /// <summary>Writes one implant per line, so that git shows which ones changed.</summary>
    public void Write(Stream stream)
    {
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true) { NewLine = "\n" };
        writer.WriteLine(FormattableString.Invariant($"{{\"format\":{FormatVersion},\"release\":\"{Source.Release}\",\"build\":{Source.Build},"));
        writer.WriteLine("\"implants\":[");
        writer.WriteLine(string.Join(",\n", All.OrderBy(implant => implant.Id.Value)
            .Select(i => JsonSerializer.Serialize(new(i.Id.Value, i.Name.English, i.Name.Others, i.Slot), ImplantDataJson.Readable.ImplantRecord))));
        writer.WriteLine("]}");
    }
}

internal sealed record ImplantFile(int Format, string Release, int Build, ImplantRecord[] Implants);

internal sealed record ImplantRecord(int Id, string Name, Translations? Names, int Slot);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(ImplantFile))]
[JsonSerializable(typeof(ImplantRecord))]
internal sealed partial class ImplantDataJson : JsonSerializerContext
{
    public static ImplantDataJson Readable =>
        field ??= new(new JsonSerializerOptions(Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
