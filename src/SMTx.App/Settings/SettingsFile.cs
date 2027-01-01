using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using SMTx.App.Travel;

namespace SMTx.App.Settings;

/// <summary>Converts settings to and from the text of their file, including files from older versions.</summary>
internal static class SettingsFile
{
    /// <summary>The first version that stores the map layers together.</summary>
    private const int WithLayers = 5;

    /// <summary>Settings that the player never changed are left out, so that a later version can still change their defaults.</summary>
    private static readonly JsonTypeInfo<AppSettings> Type = (JsonTypeInfo<AppSettings>)new JsonSerializerOptions(SettingsJson.Default.Options)
    {
        TypeInfoResolver = SettingsJson.Default.WithAddedModifier(LeaveOutUsual(new AppSettings())).WithAddedModifier(LeaveOutUsual(new TravelSettings())),
    }.GetTypeInfo(typeof(AppSettings));

    public static byte[] Write(AppSettings settings) => JsonSerializer.SerializeToUtf8Bytes(settings, Type);

    /// <summary>The settings, converted to this version.</summary>
    /// <exception cref="JsonException">It is not a settings file, or it is from a newer version.</exception>
    public static AppSettings Read(ReadOnlySpan<byte> text)
    {
        JsonNode? file;
        try
        {
            file = JsonNode.Parse(text);
            if (file is JsonObject all && !(all["version"] is JsonValue version && version.TryGetValue(out int number) && number >= WithLayers))
            {
                GatherLayers(all);
            }
        }
        catch (ArgumentException error)
        {
            throw new JsonException(error.Message, error); // the same name appears twice
        }

        var settings = file.Deserialize(Type) ?? throw new JsonException("The file is empty.");
        return settings.Version > AppSettings.CurrentVersion ? throw new JsonException($"Version {settings.Version} is from a newer SMTx.") : settings.Converted();
    }

    /// <summary>Up to version 4, each layer was stored with the settings of what it shows, and under a different name in the workspaces.</summary>
    private static void GatherLayers(JsonObject file)
    {
        var (live, fleet, travel) = (file["live"] as JsonObject, file["fleet"] as JsonObject, file["travel"] as JsonObject);
        Gather(file,
        [
            (file, "markers", "markers"), (file, "constellationBorders", "constellationBorders"), (file, "regionNames", "regionNames"),
            (live, "characterNames", "characterNames"), (live, "offlineCharacters", "offlineCharacters"), (live, "homes", "homes"), (live, "clones", "clones"), (fleet, "onMap", "fleet"),
            (travel, "showBridges", "bridges"), (travel, "showHoles", "holes"), (travel, "showBeacons", "beacons"), (travel?["jumps"] as JsonObject, "showRange", "range"),
        ]);

        var saved = (file["workspaces"] as JsonArray ?? []).Select(workspace => (workspace as JsonObject)?["content"]);
        foreach (var workspace in saved.Append(file["ownWorkspace"]).OfType<JsonObject>())
        {
            string[] names = ["markers", "constellationBorders", "regionNames", "characterNames", "offlineCharacters", "homes", "clones", "fleet", "bridges", "holes", "beacons", "range"];
            Gather(workspace, [.. names.Select(name => (workspace, name, name))]);
        }
    }

    private static void Gather(JsonObject target, (JsonObject? From, string Name, string NewName)[] moves)
    {
        var layers = new JsonObject();
        foreach (var (from, name, newName) in moves)
        {
            if (from?[name] is { } value)
            {
                from.Remove(name);
                layers[newName] = value;
            }
        }

        if (layers.Count > 0)
        {
            target["layers"] = layers;
        }
    }

    /// <summary>Only for groups of settings. Individual settings are always written.</summary>
    /// <param name="usual">The defaults of a new installation.</param>
    private static Action<JsonTypeInfo> LeaveOutUsual<T>(T usual)
        where T : class => type =>
    {
        if (type.Type != typeof(T))
        {
            return;
        }

        foreach (var property in type.Properties.Where(property => property is { Get: not null, PropertyType.IsValueType: false } && property.PropertyType != typeof(string)))
        {
            if (property.Get!(usual) is { } normal)
            {
                property.ShouldSerialize = (_, value) => value is not null && !value.Equals(normal);
            }
        }
    };
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true,
    WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
