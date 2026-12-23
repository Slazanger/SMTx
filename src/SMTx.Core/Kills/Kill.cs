using System.Collections.Immutable;
using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Ships;

namespace SMTx.Core.Kills;

[Flags]
public enum KillTraits
{
    None = 0,

    /// <summary>Only computer players shot.</summary>
    Npc = 1,

    /// <summary>The victim was in an escape pod.</summary>
    Pod = 2,

    Smartbombs = 4,

    /// <summary>One of the attackers flew a ship that stops others from warping away.</summary>
    Bubbles = 8,
}

/// <summary>One side of a kill. What is null is not known, or a computer player.</summary>
public sealed record KillParty(CharacterId? Character, CorporationId? Corporation, AllianceId? Alliance, FactionId? Faction, ShipId? Ship);

/// <summary>A ship that was destroyed.</summary>
/// <param name="Gate">Where the stargate leads to that it happened at. Null if it was somewhere else.</param>
/// <param name="Pilots">The players among the attackers.</param>
/// <param name="Attackers">How many shot, with computer players.</param>
/// <param name="Value">In ISK.</param>
public sealed record Kill(
    long Id, DateTimeOffset Time, SystemId System, SystemId? Gate, KillParty Victim, KillParty? FinalBlow, ImmutableArray<CharacterId> Pilots, int Attackers, double Value, KillTraits Traits)
{
    public bool IsPod => Traits.HasFlag(KillTraits.Pod);

    public bool IsNpc => Traits.HasFlag(KillTraits.Npc);
}
