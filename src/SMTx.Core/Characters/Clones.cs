using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Characters;

/// <summary>An implant's type ID in the game.</summary>
public readonly record struct ImplantId(int Value);

/// <summary>A station or player structure that holds a clone.</summary>
/// <param name="Name">Only for a structure, if EVE reveals it to the character. Stations are in the map data.</param>
/// <param name="System">Likewise.</param>
public sealed record ClonePlace(long Id, bool IsStructure, string? Name = null, SystemId? System = null);

/// <param name="Name">The name that the player gave it. Null if they did not.</param>
public sealed record JumpClone(long Id, string? Name, ClonePlace Place, ImmutableArray<ImplantId> Implants);

/// <summary>A character's clones, which players also call pods.</summary>
/// <param name="Implants">The implants in the character's current clone.</param>
/// <param name="Home">Where the character wakes up after losing their pod. Null if EVE does not say.</param>
/// <param name="LastJump">When the character last jumped to another clone. Null if they never did.</param>
public sealed record CloneState(ImmutableArray<ImplantId> Implants, ClonePlace? Home, ImmutableArray<JumpClone> Jumps, DateTimeOffset? LastJump);
