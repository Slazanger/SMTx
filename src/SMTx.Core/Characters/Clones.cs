using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Characters;

/// <summary>The game's type ID of an implant.</summary>
public readonly record struct ImplantId(int Value);

/// <summary>A station or a player's structure where a clone lies.</summary>
/// <param name="Name">Of a structure, if EVE tells it to the character. Stations are in the map data.</param>
/// <param name="System">The same.</param>
public sealed record ClonePlace(long Id, bool IsStructure, string? Name = null, SystemId? System = null);

/// <param name="Name">What the player called it. Null if they did not.</param>
public sealed record JumpClone(long Id, string? Name, ClonePlace Place, ImmutableArray<ImplantId> Implants);

/// <summary>The clones of a character, which players also call pods.</summary>
/// <param name="Implants">Those the character has in now.</param>
/// <param name="Home">Where the character wakes up after losing the pod. Null if EVE does not say.</param>
/// <param name="LastJump">When the character last jumped to another clone. Null if they never did.</param>
public sealed record CloneState(ImmutableArray<ImplantId> Implants, ClonePlace? Home, ImmutableArray<JumpClone> Jumps, DateTimeOffset? LastJump);
