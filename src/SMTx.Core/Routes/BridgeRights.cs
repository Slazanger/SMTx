using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;

namespace SMTx.Core.Routes;

public enum BridgeAccess
{
    /// <summary>The pilot's alliance or the system's owner is unknown.</summary>
    Unknown,

    Allowed,
    Refused,
}

/// <summary>
/// Which jump bridges a pilot may use. Since 22 September 2026, only the alliance that holds the system where the jump starts may use them. An access
/// list can still shut out some of its pilots, and only its managers can read that list.
/// </summary>
/// <param name="Pilot">Null if unknown.</param>
/// <param name="Holders">Who holds which system. Null if unknown.</param>
public sealed record BridgeRights(Affiliation? Pilot, SovereigntyMap? Holders)
{
    public static BridgeRights Unknown { get; } = new(null, null);

    /// <param name="system">Where the jump starts.</param>
    public BridgeAccess From(SystemId system) =>
        Pilot is null ? BridgeAccess.Unknown
        : Pilot.Alliance is not { } alliance ? BridgeAccess.Refused
        : Holders is null ? BridgeAccess.Unknown
        : Holders.Find(system)?.Alliance == alliance ? BridgeAccess.Allowed
        : BridgeAccess.Refused;

    /// <summary>Neither end lets the pilot through.</summary>
    public bool Refuses(JumpBridge bridge) => From(bridge.A) == BridgeAccess.Refused && From(bridge.B) == BridgeAccess.Refused;
}
