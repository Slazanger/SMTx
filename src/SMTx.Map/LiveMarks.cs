using System.Collections.Immutable;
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

/// <summary>
/// What changes while the player watches. Never changes once made. Each part is compared by the array it is in, so keep the same array while
/// it holds the same marks: only the layers whose array is another are made again.
/// </summary>
/// <param name="Danger">Every system in the danger zone of a character.</param>
public sealed record LiveMarks(ImmutableArray<HostileMark> Hostiles, ImmutableArray<CharacterMark> Characters, ImmutableArray<SystemId> Danger)
{
    public static LiveMarks None { get; } = new([], [], []);
}
