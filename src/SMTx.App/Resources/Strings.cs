using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace SMTx.App.Resources;

/// <summary>
/// Every text the player sees, in the chosen language. The build makes a property for each entry of Strings.resx, which is
/// English. There is a file for each other language of <see cref="AppLanguage"/>.
/// </summary>
public static partial class Strings
{
    private static readonly ResourceManager Texts = new(typeof(Strings).FullName!, typeof(Strings).Assembly);

    /// <summary>
    /// The language to read. Set once at the start and when the player chooses another. Not the thread's culture, because a
    /// change to that ends with the callback it is made in.
    /// </summary>
    public static CultureInfo Culture { get; set; } = CultureInfo.CurrentUICulture;

    /// <summary>Fills in the {0} places of a text.</summary>
    public static string Format(string text, params ReadOnlySpan<object?> values) => string.Format(CultureInfo.CurrentCulture, text, values);

    private static string Get([CallerMemberName] string name = "") =>
        Texts.GetString(name, Culture) ?? throw new MissingManifestResourceException($"Strings.resx has no \"{name}\".");
}
