using System.Collections.Immutable;
using SMTx.Core.Maps;
using SMTx.Core.Ships;

namespace SMTx.Core.Characters;

public enum FleetState
{
    /// <summary>Not in a fleet.</summary>
    None,

    /// <summary>In a fleet, but EVE tells only its boss who else is in it.</summary>
    NotBoss,
    Boss,
}

public readonly record struct FleetMember(CharacterId Id, SystemId System, ShipId Ship);

/// <param name="Members">Empty for everybody but the boss.</param>
public sealed record Fleet(FleetState State, ImmutableArray<FleetMember> Members);
