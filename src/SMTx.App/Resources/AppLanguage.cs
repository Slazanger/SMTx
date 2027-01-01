using System.Globalization;
using SMTx.Core.Maps;

namespace SMTx.App.Resources;

/// <summary>A language the whole app can be shown in. There is one for each language that has names in the map data.</summary>
/// <param name="Code">Identifies the file with the texts, and is saved in the settings.</param>
/// <param name="Name">In the language itself, so that players can find their own.</param>
/// <param name="LatinName">For devices that cannot display the name before that language is chosen. Null where every device can.</param>
public sealed record AppLanguage(string Code, string Name, NameLanguage Names, string? LatinName = null)
{
    public static IReadOnlyList<AppLanguage> All { get; } =
    [
        new("en", "English", NameLanguage.English),
        new("de", "Deutsch", NameLanguage.German),
        new("es", "Español", NameLanguage.Spanish),
        new("fr", "Français", NameLanguage.French),
        new("ja", "日本語", NameLanguage.Japanese, "Nihongo (Japanese)"),
        new("ko", "한국어", NameLanguage.Korean, "Hangugeo (Korean)"),
        new("ru", "Русский", NameLanguage.Russian),
        new("zh-Hans", "简体中文", NameLanguage.Chinese, "Jianti Zhongwen (Chinese)"),
    ];

    public CultureInfo Culture => CultureInfo.GetCultureInfo(Code);

    /// <summary>The chosen language, falling back to the operating system's, then to English.</summary>
    public static AppLanguage Choose(string? code, CultureInfo system) =>
        All.FirstOrDefault(language => language.Code == code)
        ?? All.FirstOrDefault(language => language.Culture.TwoLetterISOLanguageName == system.TwoLetterISOLanguageName)
        ?? All[0];
}
