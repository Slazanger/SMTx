using System.Collections.Immutable;
using SkiaSharp;
using SMTx.Core.Intel;
using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>What the intel channels say about a system.</summary>
/// <param name="Count">Null if nobody gave a number.</param>
/// <param name="IsGuess">Only a short form of the system's name was given, so it could be a different system.</param>
public readonly record struct HostileMark(SystemId System, IntelAge Age, int? Count = null, bool IsClear = false, bool IsGuess = false);

/// <summary>One of the player's characters.</summary>
/// <param name="IsActive">The character that maps follow.</param>
/// <param name="HasWarning">Something has happened to the character that the player should look at.</param>
public readonly record struct CharacterMark(SystemId System, string Name, bool IsOnline = true, bool IsActive = false, bool HasWarning = false);

/// <summary>Members of the player's fleet in one system.</summary>
/// <param name="Short">One line for all of them.</param>
/// <param name="Lines">The longer text, for which there is room when zoomed in.</param>
public readonly record struct FleetMark(SystemId System, string Short, string Lines);

/// <param name="Count">Ships and pods destroyed recently.</param>
public readonly record struct KillMark(SystemId System, int Count);

/// <summary>Somebody is probably waiting at a gate.</summary>
/// <param name="Gate">The system that the gate leads to.</param>
public readonly record struct CampMark(SystemId System, SystemId Gate);

/// <summary>A group of pilots moving around.</summary>
/// <param name="Path">The systems it has been in, most recent last. Compared by array, like the marks themselves.</param>
public readonly record struct GangMark(ImmutableArray<SystemId> Path, int Pilots);

/// <summary>A system that the player has bookmarked.</summary>
public readonly record struct BookmarkMark(SystemId System, SKColor Colour);

/// <summary>Where the player's characters wake up, or where clones are waiting for them. Only one of each kind per system.</summary>
/// <param name="IsHome">The home station is here. Otherwise it is a jump clone.</param>
public readonly record struct CloneMark(SystemId System, bool IsHome);

/// <summary>
/// Everything that changes while the player watches. Immutable. Each part is compared by its array, so keep the same array for as long as
/// it holds the same marks: only layers whose array has changed are recreated.
/// </summary>
/// <param name="Danger">Every system in a character's danger zone.</param>
public sealed record LiveMarks(ImmutableArray<HostileMark> Hostiles, ImmutableArray<CharacterMark> Characters, ImmutableArray<SystemId> Danger)
{
    public ImmutableArray<KillMark> Kills { get; init; } = [];

    public ImmutableArray<CampMark> Camps { get; init; } = [];

    public ImmutableArray<GangMark> Gangs { get; init; } = [];

    public ImmutableArray<BookmarkMark> Bookmarks { get; init; } = [];

    public ImmutableArray<CloneMark> Clones { get; init; } = [];

    public ImmutableArray<FleetMark> Fleet { get; init; } = [];

    public static LiveMarks None { get; } = new([], [], []);
}
