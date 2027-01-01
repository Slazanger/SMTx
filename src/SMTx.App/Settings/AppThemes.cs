using SkiaSharp;
using SMTx.App.Resources;
using SMTx.Map;

namespace SMTx.App.Settings;

/// <summary>
/// The colours of the app around the map. Everything else in Theme/Tokens.axaml is derived from these. Colours with a meaning in EVE, such as security and standings, are not here: they
/// stay the same in every theme.
/// </summary>
/// <param name="Id">This is saved, so it must never change.</param>
/// <param name="Panel">Headers, toolbars and menus.</param>
/// <param name="Elevated">Buttons and boxes on a panel.</param>
/// <param name="Map">The background of a map that follows the theme.</param>
public sealed record AppTheme(
    string Id,
    Func<string> Name,
    bool IsLight,
    SKColor Background,
    SKColor Panel,
    SKColor Elevated,
    SKColor Hover,
    SKColor Selected,
    SKColor Text,
    SKColor SecondaryText,
    SKColor MutedText,
    SKColor Border,
    SKColor Accent,
    SKColor Map)
{
    /// <summary>The colour for anything drawn on the accent, such as the tick in a box.</summary>
    public SKColor OnAccent => MapTheme.TextOn(Accent);

    /// <summary>The colours of a map that follows the app's theme.</summary>
    public MapTheme MapColours => (IsLight ? MapTheme.Light : MapTheme.Dark) with { Background = Map };

    /// <summary>
    /// A colour with a meaning, such as "out of date", adjusted for this theme. It is blended towards the text colour until it has enough contrast on every background of the
    /// theme, while still looking like the same colour.
    /// </summary>
    public SKColor Readable(SKColor colour)
    {
        double least = IsLight ? 4.4 : 3.5;
        for (float part = 0; part < 0.6f; part += 0.05f)
        {
            var now = MapTheme.Mix(colour, Text, part);
            if (new[] { Background, Panel, Elevated }.All(background => Contrast(now, background) >= least))
            {
                return now;
            }
        }

        return Text;
    }

    /// <summary>From 1 for identical colours to 21 for black on white, as defined by WCAG.</summary>
    public static double Contrast(SKColor one, SKColor other)
    {
        var (a, b) = (Light(one), Light(other));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);

        static double Light(SKColor colour) => (0.2126 * Part(colour.Red)) + (0.7152 * Part(colour.Green)) + (0.0722 * Part(colour.Blue));
        static double Part(byte value) => value / 255.0 is var part && part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
    }
}

public static class AppThemes
{
    /// <summary>The first is the default for a new installation.</summary>
    public static IReadOnlyList<AppTheme> All { get; } =
    [
        Make("ash", () => Strings.ThemeAsh, false, 0x242322, 0x343331, 0x403E3B, 0x4A4743, 0x514C46, 0xEAE6E1, 0xB8B1A8, 0x8F8981, 0x504C47, 0xB5ADA2, 0x1F1E1D),
        Make("graphite", () => Strings.ThemeGraphite, false, 0x17191C, 0x25292E, 0x30353B, 0x363C43, 0x34424D, 0xE6E8EB, 0xA0A7AE, 0x747D86, 0x3A4047, 0x7D9DB5, 0x14181E),
        Make("midnight", () => Strings.ThemeMidnight, false, 0x101722, 0x1B2735, 0x283748, 0x34465A, 0x2B4560, 0xE3EAF2, 0xA5B5C7, 0x73879C, 0x35485C, 0x6B9FD0, 0x101723),
        Make("carbon", () => Strings.ThemeCarbon, false, 0x0D0E10, 0x1A1C20, 0x26292E, 0x30343A, 0x353B43, 0xF0F1F3, 0xB8BDC4, 0x858B94, 0x3B4047, 0xB0B5BC, 0x0E0F11),
        Make("slate", () => Strings.ThemeSlate, false, 0x1B242C, 0x2B3640, 0x374550, 0x435360, 0x3B5366, 0xE5EBEF, 0xAFBDC7, 0x8294A1, 0x465662, 0x84A3BA, 0x19222A),

        // The accent is also used for links, and the muted text is small, so both are dark enough to read on grey.
        Make("light-grey", () => Strings.ThemeLightGrey, true, 0xE8EAED, 0xFFFFFF, 0xF3F5F7, 0xE4E9EE, 0xD9E5EF, 0x202830, 0x4D5B68, 0x5A6772, 0xC7CFD7, 0x3F688C, 0xEBEDF0),
    ];

    /// <summary>The theme in use. The first one if the saved ID is unknown.</summary>
    public static AppTheme Current(AppSettings settings) => All.FirstOrDefault(theme => theme.Id == settings.Look.Theme) ?? All[0];

    private static AppTheme Make(string id, Func<string> name, bool isLight, params ReadOnlySpan<uint> colours)
    {
        Span<SKColor> all = stackalloc SKColor[colours.Length];
        for (int i = 0; i < colours.Length; i++)
        {
            all[i] = new SKColor(0xFF000000 | colours[i]);
        }

        return new(id, name, isLight, all[0], all[1], all[2], all[3], all[4], all[5], all[6], all[7], all[8], all[9], all[10]);
    }
}

/// <summary>How closely everything is spaced. It only changes sizes, never what is shown.</summary>
public enum InterfaceDensity
{
    Comfortable,
    Compact,
    Touch,
}

/// <summary>The app's appearance, apart from its text size and the colours of the map.</summary>
/// <param name="Theme">The ID of an <see cref="AppTheme"/>.</param>
/// <param name="Nodes">The brightness of systems on the map, up to 1.</param>
/// <param name="Connections">The same for the lines between them. Routes, bridges and anything highlighted keep their full strength.</param>
/// <param name="Still">Turns off all movement and fading.</param>
/// <param name="StrongFocus">A thick frame in the text colour around the element with keyboard focus.</param>
/// <param name="ColoursAlliances">Alliance names are shown in the colour of their standing, followed by its number.</param>
public sealed record AppearanceSettings(
    string Theme = "ash", InterfaceDensity Density = InterfaceDensity.Comfortable, float Nodes = 1, float Connections = 1, bool Still = false, bool StrongFocus = false, bool ColoursAlliances = true)
{
    /// <summary>Any darker than this and they can no longer be seen.</summary>
    public const float MinNodes = 0.4f, MinConnections = 0.2f;
}
