using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace SMTx.App.Resources;

/// <summary>
/// Every text the player sees, in the chosen language. The build generates a property for each entry of Strings.resx, which is
/// in English. Each other language of <see cref="AppLanguage"/> has its own file.
/// </summary>
public static partial class Strings
{
    private static readonly ResourceManager Texts = new(typeof(Strings).FullName!, typeof(Strings).Assembly);

    /// <summary>
    /// The language in use. Set once at the start and again when the player chooses another. This is not the thread's culture, because a
    /// change to that is lost when the callback that made it ends.
    /// </summary>
    public static CultureInfo Culture { get; set; } = CultureInfo.CurrentUICulture;

    /// <summary>Fills in the {0} placeholders of a text.</summary>
    public static string Format(string text, params ReadOnlySpan<object?> values) => string.Format(CultureInfo.CurrentCulture, text, values);

    private static string Get([CallerMemberName] string name = "") =>
        Texts.GetString(name, Culture) ?? throw new MissingManifestResourceException($"Strings.resx has no \"{name}\".");
}
