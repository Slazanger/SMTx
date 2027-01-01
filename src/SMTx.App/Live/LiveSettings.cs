using SMTx.App.Events;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Intel;
using SMTx.Core.Routes;

namespace SMTx.App.Live;

/// <summary>Where the logs are and which channels to read.</summary>
/// <param name="Folder">Null to use the folder that was found automatically.</param>
/// <param name="Channels">Parts of the names of intel channels. Null for the app's defaults; the same goes for the other lists.</param>
/// <param name="IsSetUp">The player has seen the setup or dismissed it.</param>
public sealed record LogSettings(
    string? Folder = null, IReadOnlyList<string>? Channels = null, IReadOnlyList<string>? ClearWords = null, IReadOnlyList<string>? Ignored = null, bool IsSetUp = false)
{
    public IntelFilters ToFilters() => new(
        Channels is null ? IntelFilters.Default.Channels : [.. Channels],
        ClearWords is null ? IntelFilters.Default.ClearWords : [.. ClearWords],
        Ignored is null ? IntelFilters.Default.Ignored : [.. Ignored]);
}

/// <summary>What the lists of reports and game events show.</summary>
/// <param name="Jumps">Only show reports within this many jumps of a character. Null for all.</param>
/// <param name="HideQuiet">Hide questions and "clear" reports.</param>
/// <param name="Kills">Show kills near a character among the reports.</param>
/// <param name="ShowCombat">Applies to the game log.</param>
/// <param name="Mode">How the intel panel displays its events.</param>
/// <param name="Kind">Only show events of this kind. Null for all.</param>
/// <param name="KillMode">How the kills panel displays its kills.</param>
/// <param name="CampMode">The same for the panel with gatecamps and gangs.</param>
/// <param name="Minutes">How far back to show events, in minutes. Null for all that are kept.</param>
public sealed record FeedSettings(
    int? Jumps = null, bool NearestFirst = false, bool HideQuiet = false, bool ShowCombat = true, bool Kills = true, EventMode Mode = EventMode.Compact, EventKind? Kind = null, int? Minutes = null,
    EventMode KillMode = EventMode.Compact, EventMode CampMode = EventMode.Compact);

/// <summary>How reports and characters look on the map, and which character is active.</summary>
/// <param name="FollowWindow">The character whose EVE client is in use becomes the active one.</param>
/// <param name="Pinned">The character that stays active, whichever client is in use and even after a restart. Null for none.</param>
public sealed record LiveMapSettings(
    int FreshSeconds = 30, int StaleSeconds = 120, int HistoricSeconds = 600, bool FollowWindow = true, string? Pinned = null)
{
    public const int LongestSeconds = 3600;

    public IntelAges ToAges() => new(Seconds(FreshSeconds), Seconds(StaleSeconds), Seconds(HistoricSeconds));

    private static TimeSpan Seconds(int seconds) => TimeSpan.FromSeconds(Math.Clamp(seconds, 0, LongestSeconds));
}

/// <summary>What the app requests from the internet.</summary>
/// <param name="Kills">Read every kill from zKillboard.</param>
/// <param name="KillMinutes">How long a kill stays on the map and in the list.</param>
/// <param name="Scope">Which kills are in the list.</param>
/// <param name="Pods">Include escape pods in the list.</param>
/// <param name="FightsInRegion">Only list sovereignty fights in the region shown on the map.</param>
public sealed record WorldSettings(bool Kills = true, int KillMinutes = WorldSettings.DefaultMinutes, KillScope Scope = KillScope.Region, bool Pods = true, bool FightsInRegion = false)
{
    public const int DefaultMinutes = 30, MinMinutes = 5, MaxMinutes = 60;
}

/// <summary>The player's choices for one character.</summary>
/// <param name="DangerZone">Show the danger zone around them on the map.</param>
/// <param name="DangerJumps">The radius of the danger zone, in gate jumps.</param>
/// <param name="Alerts">Whether this character can trigger alerts.</param>
/// <param name="Jumps">Null to use the shared ship and skill.</param>
/// <param name="RouteOptions">Null to use the shared route options.</param>
/// <param name="EarlierJumps">The value of <paramref name="Jumps"/> before the player went back to the shared one. It has no effect until they want their own again.</param>
/// <param name="EarlierRouteOptions">The same for <paramref name="RouteOptions"/>.</param>
public sealed record CharacterSettings(
    bool DangerZone = false, int DangerJumps = CharacterSettings.DefaultJumps, bool Alerts = true, OwnJumps? Jumps = null, RouteOptions? RouteOptions = null, OwnJumps? EarlierJumps = null, RouteOptions? EarlierRouteOptions = null)
{
    public const int DefaultJumps = 5, MaxJumps = 10;

    /// <summary>Turns the character's own ship and skill on or off. Turning them on brings back the player's earlier choice.</summary>
    /// <param name="first">The initial values if the player has never chosen any.</param>
    internal CharacterSettings WithOwnJumps(bool own, OwnJumps first) => own == Jumps is not null ? this
        : own ? this with { Jumps = EarlierJumps ?? first, EarlierJumps = null } : this with { Jumps = null, EarlierJumps = Jumps };

    /// <summary>The same for route options.</summary>
    internal CharacterSettings WithOwnRouteOptions(bool own, RouteOptions first) => own == RouteOptions is not null ? this
        : own ? this with { RouteOptions = EarlierRouteOptions ?? first, EarlierRouteOptions = null } : this with { RouteOptions = null, EarlierRouteOptions = RouteOptions };
}

/// <summary>The ship, skill and fuel for one character's jumps.</summary>
/// <param name="Skill">The level of Jump Drive Calibration.</param>
/// <param name="Fuel">Null if it has never been changed.</param>
public sealed record OwnJumps(JumpClass Ship, int Skill, JumpFuel? Fuel = null);

/// <summary>How one character's routes are found. Each part means the same as in <see cref="TravelSettings"/>.</summary>
public sealed record RouteOptions(RouteMode Mode, bool Bridges, bool Thera, bool Turnur, bool Zarzakh, HoleSize Ship, bool AroundDanger);

internal static class SavedCharacters
{
    public static void ChangeCharacter(this SettingsService settings, string name, Func<CharacterSettings, CharacterSettings> change) => settings.Change(s =>
    {
        var characters = new Dictionary<string, CharacterSettings>(s.Characters ?? new Dictionary<string, CharacterSettings>());
        characters[name] = change(characters.GetValueOrDefault(name) ?? new());
        return s with { Characters = characters };
    });
}
