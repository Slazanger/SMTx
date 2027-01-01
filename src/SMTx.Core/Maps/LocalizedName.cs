using System.Text.Json.Serialization;

namespace SMTx.Core.Maps;

/// <summary>The languages in CCP's export, which are those of the EVE client.</summary>
public enum NameLanguage
{
    English,
    German,
    Spanish,
    French,
    Japanese,
    Korean,
    Russian,
    Chinese,
}

/// <summary>A name in the languages other than English. Null where it is the same as the English name, as most names are in most languages.</summary>
public sealed record Translations(
    [property: JsonPropertyName("de")] string? German = null,
    [property: JsonPropertyName("es")] string? Spanish = null,
    [property: JsonPropertyName("fr")] string? French = null,
    [property: JsonPropertyName("ja")] string? Japanese = null,
    [property: JsonPropertyName("ko")] string? Korean = null,
    [property: JsonPropertyName("ru")] string? Russian = null,
    [property: JsonPropertyName("zh")] string? Chinese = null)
{
    public string? In(NameLanguage language) => language switch
    {
        NameLanguage.German => German,
        NameLanguage.Spanish => Spanish,
        NameLanguage.French => French,
        NameLanguage.Japanese => Japanese,
        NameLanguage.Korean => Korean,
        NameLanguage.Russian => Russian,
        NameLanguage.Chinese => Chinese,
        _ => null,
    };
}

/// <summary>A name in every language the app supports. Falls back to English where there is no translation.</summary>
public readonly record struct LocalizedName(string English, Translations? Others = null)
{
    /// <summary>Leaves out every translation that is empty or the same as the English name.</summary>
    public static LocalizedName Create(string english, Translations others)
    {
        Translations different = new(
            Different(others.German), Different(others.Spanish), Different(others.French), Different(others.Japanese),
            Different(others.Korean), Different(others.Russian), Different(others.Chinese));
        return new(english, different == new Translations() ? null : different);

        string? Different(string? name) => string.IsNullOrEmpty(name) || name == english ? null : name;
    }

    public string In(NameLanguage language) => Others?.In(language) ?? English;

    public override string ToString() => English;
}
