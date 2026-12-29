using System.Collections.Immutable;
using SkiaSharp;
using SMTx.Core.Intel;
using SMTx.Core.Maps;

namespace SMTx.Map;

/// <summary>What the intel channels say about a system.</summary>
/// <param name="Count">Null if nobody said how many.</param>
/// <param name="IsGuess">The system was only named in short, so it can be another one.</param>
public readonly record struct HostileMark(SystemId System, IntelAge Age, int? Count = null, bool IsClear = false, bool IsGuess = false);

/// <summary>One of the player's characters.</summary>
/// <param name="IsActive">The one that maps follow.</param>
/// <param name="HasWarning">Something happened to them that the player should look at.</param>
public readonly record struct CharacterMark(SystemId System, string Name, bool IsOnline = true, bool IsActive = false, bool HasWarning = false);

/// <summary>Members of the player's fleet in one system.</summary>
/// <param name="Short">One line for all of them.</param>
/// <param name="Lines">What there is room for close by.</param>
public readonly record struct FleetMark(SystemId System, string Short, string Lines);

/// <param name="Count">Ships and pods that were destroyed lately.</param>
public readonly record struct KillMark(SystemId System, int Count);

/// <summary>Somebody probably waits at a gate.</summary>
/// <param name="Gate">The system the gate leads to.</param>
public readonly record struct CampMark(SystemId System, SystemId Gate);

/// <summary>A group that moves around.</summary>
/// <param name="Path">Where it was, the last place at the end. Compared by the array, like the marks themselves.</param>
public readonly record struct GangMark(ImmutableArray<SystemId> Path, int Pilots);

/// <summary>A system that the player marked.</summary>
public readonly record struct BookmarkMark(SystemId System, SKColor Colour);

/// <summary>Where characters of the player wake up, or where clones wait for them. Only one of each kind in a system.</summary>
/// <param name="IsHome">The home station is there. Otherwise it is a jump clone.</param>
public readonly record struct CloneMark(SystemId System, bool IsHome);

/// <summary>
/// What changes while the player watches. Never changes once made. Each part is compared by the array it is in, so keep the same array while
/// it holds the same marks: only the layers whose array is another are made again.
/// </summary>
/// <param name="Danger">Every system in the danger zone of a character.</param>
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
