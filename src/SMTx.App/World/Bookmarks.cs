using System.Collections.Immutable;
using System.Globalization;
using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Maps;

namespace SMTx.App.World;

/// <summary>A system that the player bookmarked.</summary>
/// <param name="Colour">"#RRGGBB".</param>
/// <param name="Alerts">Alert the player to reports and kills there, according to the rules for bookmarks.</param>
public sealed record Bookmark(int System, string Colour = Bookmarks.DefaultColour, string? Note = null, bool Alerts = false)
{
    // Not saved, because it is only another form of the number.
    [System.Text.Json.Serialization.JsonIgnore]
    public SystemId Id => new(System);
}

/// <summary>Reads and changes the player's bookmarks, which are in the settings.</summary>
public static class Bookmarks
{
    public const string DefaultColour = "#FFD84D";

    /// <summary>Colours that are easy to tell apart, even for most colour-blind players.</summary>
    public static IReadOnlyList<Choice<string>> Colours =>
    [
        new(DefaultColour, Strings.ColourYellow), new("#4CC76A", Strings.ColourGreen), new("#4DA6FF", Strings.ColourBlue), new("#FF6B6B", Strings.ColourRed),
        new("#D78CFF", Strings.ColourPurple), new("#F2F5F8", Strings.ColourWhite),
    ];

    public static IReadOnlyList<Bookmark> All(this SettingsService settings) => settings.Current.Bookmarks ?? [];

    public static Bookmark? Find(this SettingsService settings, SystemId system) => settings.All().FirstOrDefault(bookmark => bookmark.System == system.Value);

    /// <summary>Adds a bookmark, replacing the system's existing one if there is one.</summary>
    public static void Put(this SettingsService settings, Bookmark bookmark)
    {
        var all = settings.All().ToImmutableArray();
        int at = all.ToList().FindIndex(other => other.System == bookmark.System);
        if (at < 0 || all[at] != bookmark)
        {
            settings.Change(s => s with { Bookmarks = at < 0 ? all.Add(bookmark) : all.SetItem(at, bookmark) });
        }
    }

    public static void Remove(this SettingsService settings, SystemId system)
    {
        if (settings.Find(system) is { } bookmark)
        {
            settings.Change(s => s with { Bookmarks = [.. settings.All().Where(other => other != bookmark)] });
        }
    }

    /// <summary>The colour to draw with. Text that is not a colour, which can only come from a file, gives the default one.</summary>
    public static SKColor ColourOf(this Bookmark bookmark) =>
        bookmark.Colour.Length == 7 && uint.TryParse(bookmark.Colour.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb) ? new SKColor(rgb | 0xFF000000) : new(0xFFFFD84D);
}
