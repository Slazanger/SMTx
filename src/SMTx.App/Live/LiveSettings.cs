using SMTx.App.Events;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Intel;
using SMTx.Core.Routes;

namespace SMTx.App.Live;

/// <summary>Where the logs are and what to read in them.</summary>
/// <param name="Folder">Null for the folder that was found.</param>
/// <param name="Channels">Parts of the names of intel channels. Null for the ones the app starts with, and so on.</param>
/// <param name="IsSetUp">The player has seen the setup, or did not want it.</param>
public sealed record LogSettings(
    string? Folder = null, IReadOnlyList<string>? Channels = null, IReadOnlyList<string>? ClearWords = null, IReadOnlyList<string>? Ignored = null, bool IsSetUp = false)
{
    public IntelFilters ToFilters() => new(
        Channels is null ? IntelFilters.Default.Channels : [.. Channels],
        ClearWords is null ? IntelFilters.Default.ClearWords : [.. ClearWords],
        Ignored is null ? IntelFilters.Default.Ignored : [.. Ignored]);
}

/// <summary>What the lists of reports and game events show.</summary>
/// <param name="Jumps">Only reports within this many jumps of a character. Null for all.</param>
/// <param name="HideQuiet">Leave out questions and "clear".</param>
/// <param name="Kills">Put kills near a character between the reports.</param>
/// <param name="ShowCombat">For the game log.</param>
/// <param name="Mode">How the intel panel shows its events.</param>
/// <param name="Kind">Only events of this kind. Null for all.</param>
/// <param name="KillMode">How the kills panel shows its kills.</param>
/// <param name="CampMode">The same for the panel with gatecamps and gangs.</param>
/// <param name="Minutes">Only events of the last minutes. Null for all that are kept.</param>
public sealed record FeedSettings(
    int? Jumps = null, bool NearestFirst = false, bool HideQuiet = false, bool ShowCombat = true, bool Kills = true, EventMode Mode = EventMode.Compact, EventKind? Kind = null, int? Minutes = null,
    EventMode KillMode = EventMode.Compact, EventMode CampMode = EventMode.Compact);

/// <summary>How reports and characters look on the map, and who is the active one.</summary>
/// <param name="FollowWindow">The character whose EVE window is used becomes the active one.</param>
/// <param name="Pinned">Stays the active one, whatever window is used and after a restart too. Null for nobody.</param>
/// <param name="Homes">Mark the systems with the home stations of the characters.</param>
/// <param name="Clones">The same for their jump clones.</param>
public sealed record LiveMapSettings(
    int FreshSeconds = 30, int StaleSeconds = 120, int HistoricSeconds = 600, bool CharacterNames = true, bool OfflineCharacters = true, bool FollowWindow = true,
    string? Pinned = null, bool Homes = false, bool Clones = false)
{
    public const int LongestSeconds = 3600;

    public IntelAges ToAges() => new(Seconds(FreshSeconds), Seconds(StaleSeconds), Seconds(HistoricSeconds));

    private static TimeSpan Seconds(int seconds) => TimeSpan.FromSeconds(Math.Clamp(seconds, 0, LongestSeconds));
}

/// <summary>What the app asks from the internet.</summary>
/// <param name="Kills">Read every kill from zKillboard.</param>
/// <param name="KillMinutes">How long a kill counts on the map and in the list.</param>
/// <param name="Scope">Which kills are in the list.</param>
/// <param name="Pods">Lists escape pods too.</param>
/// <param name="FightsInRegion">Lists only the fights over sovereignty in the region on the map.</param>
public sealed record WorldSettings(bool Kills = true, int KillMinutes = WorldSettings.UsualMinutes, KillScope Scope = KillScope.Region, bool Pods = true, bool FightsInRegion = false)
{
    public const int UsualMinutes = 30, FewestMinutes = 5, MostMinutes = 60;
}

/// <summary>What the player chose for one character.</summary>
/// <param name="DangerZone">Show the systems around them on the map.</param>
/// <param name="DangerJumps">How far that goes, in gate jumps.</param>
/// <param name="Alerts">Whether alerts may be about this character.</param>
/// <param name="Jumps">Null for the ship and the skill that everybody shares.</param>
/// <param name="Way">Null for the route options that everybody shares.</param>
/// <param name="EarlierJumps">What <paramref name="Jumps"/> was before the player went back to what everybody shares. It counts for nothing until they want their own again.</param>
/// <param name="EarlierWay">The same for <paramref name="Way"/>.</param>
public sealed record CharacterSettings(
    bool DangerZone = false, int DangerJumps = CharacterSettings.UsualJumps, bool Alerts = true, OwnJumps? Jumps = null, OwnWay? Way = null, OwnJumps? EarlierJumps = null, OwnWay? EarlierWay = null)
{
    public const int UsualJumps = 5, MostJumps = 10;

    /// <summary>Turns a ship and a skill of their own on or off. What the player chose earlier comes back.</summary>
    /// <param name="first">What they start as if the player never chose any.</param>
    internal CharacterSettings WithOwnJumps(bool own, OwnJumps first) => own == Jumps is not null ? this
        : own ? this with { Jumps = EarlierJumps ?? first, EarlierJumps = null } : this with { Jumps = null, EarlierJumps = Jumps };

    /// <summary>The same for route options.</summary>
    internal CharacterSettings WithOwnWay(bool own, OwnWay first) => own == Way is not null ? this
        : own ? this with { Way = EarlierWay ?? first, EarlierWay = null } : this with { Way = null, EarlierWay = Way };
}

/// <summary>What one character jumps with.</summary>
/// <param name="Skill">The level of Jump Drive Calibration.</param>
/// <param name="Fuel">Null for what nobody changed yet.</param>
public sealed record OwnJumps(JumpClass Ship, int Skill, JumpFuel? Fuel = null);

/// <summary>How the routes of one character are found. Each part means the same as in <see cref="TravelSettings"/>.</summary>
public sealed record OwnWay(RouteMode Mode, bool Bridges, bool Thera, bool Turnur, bool Zarzakh, HoleSize Ship, bool AroundDanger);

internal static class SavedCharacters
{
    public static void ChangeCharacter(this SettingsService settings, string name, Func<CharacterSettings, CharacterSettings> change) => settings.Change(s =>
    {
        var characters = new Dictionary<string, CharacterSettings>(s.Characters ?? new Dictionary<string, CharacterSettings>());
        characters[name] = change(characters.GetValueOrDefault(name) ?? new());
        return s with { Characters = characters };
    });
}
