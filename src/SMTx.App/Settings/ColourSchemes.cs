using System.Collections.Immutable;
using System.Globalization;
using SkiaSharp;
using SMTx.App.Resources;
using SMTx.Map;

namespace SMTx.App.Settings;

/// <summary>One colour of a map scheme that the player can change. The key is what is saved, so it must never change.</summary>
public sealed record ThemeColour(string Key, Func<string> Name, Func<MapTheme, SKColor> Get, Func<MapTheme, SKColor, MapTheme> With);

public static class ThemeColours
{
    public static ImmutableArray<ThemeColour> All { get; } =
    [
        new("background", () => Strings.ColourBackground, t => t.Background, (t, c) => t with { Background = c }),
        new("systemName", () => Strings.ColourSystemName, t => t.SystemName, (t, c) => t with { SystemName = c }),
        new("constellationName", () => Strings.ColourConstellationName, t => t.ConstellationName, (t, c) => t with { ConstellationName = c }),
        new("regionName", () => Strings.ColourRegionName, t => t.RegionName, (t, c) => t with { RegionName = c }),
        new("exit", () => Strings.ColourExit, t => t.ExitText, (t, c) => t with { ExitText = c }),
        new("gate", () => Strings.ColourGate, t => t.Gate, (t, c) => t with { Gate = c }),
        new("constellationGate", () => Strings.ColourConstellationGate, t => t.ConstellationGate, (t, c) => t with { ConstellationGate = c }),
        new("regionGate", () => Strings.ColourRegionGate, t => t.RegionGate, (t, c) => t with { RegionGate = c }),
        new("constellationBorder", () => Strings.ColourConstellationBorder, t => t.ConstellationBorder, (t, c) => t with { ConstellationBorder = c }),
        new("constellationHighlight", () => Strings.ColourConstellationHighlight, t => t.ConstellationHighlight, (t, c) => t with { ConstellationHighlight = c }),
        new("card", () => Strings.ColourCard, t => t.CardFill, (t, c) => t with { CardFill = c }),
        new("cardOutline", () => Strings.ColourCardOutline, t => t.CardOutline, (t, c) => t with { CardOutline = c }),
        new("hostile", () => Strings.ColourHostile, t => t.Hostile, (t, c) => t with { Hostile = c }),
        new("clear", () => Strings.ColourClear, t => t.Clear, (t, c) => t with { Clear = c }),
        new("character", () => Strings.ColourCharacter, t => t.Character, (t, c) => t with { Character = c }),
        new("fleet", () => Strings.ColourFleet, t => t.Fleet, (t, c) => t with { Fleet = c }),
        new("kill", () => Strings.ColourKill, t => t.Kill, (t, c) => t with { Kill = c }),
        new("route", () => Strings.ColourRoute, t => t.Route, (t, c) => t with { Route = c }),
        new("bridge", () => Strings.ColourBridge, t => t.Bridge, (t, c) => t with { Bridge = c }),
        new("wormhole", () => Strings.ColourWormhole, t => t.Wormhole, (t, c) => t with { Wormhole = c }),
        new("reach", () => Strings.ColourReach, t => t.Reach, (t, c) => t with { Reach = c }),
        new("dangerZone", () => Strings.ColourDangerZone, t => t.DangerZone, (t, c) => t with { DangerZone = c }),
        new("selection", () => Strings.ColourSelection, t => t.Selection, (t, c) => t with { Selection = c }),
        new("hover", () => Strings.ColourHover, t => t.Hover, (t, c) => t with { Hover = c }),
    ];
}

public sealed record ColourScheme(string Id, string Name, MapTheme Theme, bool IsBuiltIn);

public static class ColourSchemes
{
    /// <summary>The map goes with the theme of the app.</summary>
    public const string Default = "app";

    /// <summary>The schemes that come with the app, then the player's own.</summary>
    public static IReadOnlyList<ColourScheme> All(AppSettings settings) =>
    [
        new(Default, Strings.SchemeFollows, AppThemes.Current(settings).MapColours, true),
        new("dark", Strings.SchemeDark, MapTheme.Dark, true),
        new("classic", Strings.SchemeClassic, MapTheme.Classic, true),
        new("light", Strings.SchemeLight, MapTheme.Light, true),
        .. (settings.Schemes ?? []).Select(s => new ColourScheme(s.Id, s.Name, Read(s), false)),
    ];

    /// <summary>The scheme in use. The default one if the saved ID is unknown.</summary>
    public static ColourScheme Current(AppSettings settings)
    {
        var all = All(settings);
        return all.FirstOrDefault(s => s.Id == settings.Scheme) ?? all[0];
    }

    /// <summary>What maps are drawn with: the scheme in use, as bright as the player wants it.</summary>
    public static MapTheme ForMaps(AppSettings settings) => Current(settings).Theme.WithBrightness(
        Math.Clamp(settings.Look.Nodes, AppearanceSettings.LeastNodes, 1), Math.Clamp(settings.Look.Connections, AppearanceSettings.LeastConnections, 1));

    public static SavedScheme Save(string id, string name, MapTheme theme) =>
        new(id, name, ThemeColours.All.ToDictionary(c => c.Key, c => ToText(c.Get(theme))));

    public static bool IsLight(MapTheme theme) => MapTheme.TextOn(theme.Background) != SKColors.White;

    private static MapTheme Read(SavedScheme saved) =>
        ThemeColours.All.Aggregate(MapTheme.Dark, (theme, colour) =>
            saved.Colours.TryGetValue(colour.Key, out string? text) && SKColor.TryParse(text, out var value) ? colour.With(theme, value) : theme);

    private static string ToText(SKColor c) => string.Create(CultureInfo.InvariantCulture, $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}");
}
