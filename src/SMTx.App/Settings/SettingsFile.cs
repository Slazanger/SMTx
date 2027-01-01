using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using SMTx.App.Travel;

namespace SMTx.App.Settings;

/// <summary>Converts settings to and from the text of their file.</summary>
internal static class SettingsFile
{
    /// <summary>Settings that the player never changed are left out, so that a later version can still change their defaults.</summary>
    private static readonly JsonTypeInfo<AppSettings> Type = (JsonTypeInfo<AppSettings>)new JsonSerializerOptions(SettingsJson.Default.Options)
    {
        AllowDuplicateProperties = false,
        TypeInfoResolver = SettingsJson.Default.WithAddedModifier(OmitDefaults(new AppSettings())).WithAddedModifier(OmitDefaults(new TravelSettings())),
    }.GetTypeInfo(typeof(AppSettings));

    public static byte[] Write(AppSettings settings) => JsonSerializer.SerializeToUtf8Bytes(settings, Type);

    /// <exception cref="JsonException">It is not a settings file, or it is from another version.</exception>
    public static AppSettings Read(ReadOnlySpan<byte> text)
    {
        var settings = JsonSerializer.Deserialize(text, Type) ?? throw new JsonException("The file is empty.");
        return settings.Version == AppSettings.CurrentVersion ? settings : throw new JsonException($"They were saved by a different version of SMTx (format {settings.Version} instead of {AppSettings.CurrentVersion}).");
    }

    /// <summary>Only for groups of settings. Individual settings are always written.</summary>
    /// <param name="usual">The defaults of a new installation.</param>
    private static Action<JsonTypeInfo> OmitDefaults<T>(T usual)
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
