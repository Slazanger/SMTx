using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;

namespace SMTx.Core.Routes;

public enum BridgeAccess
{
    /// <summary>The alliance of the pilot or the holder of the system is not known.</summary>
    Unknown,

    Allowed,
    Refused,
}

/// <summary>
/// Which jump bridges a pilot may use. Since 22 September 2026 that is only for the alliance that holds the system in which the jump starts. An access list can still shut
/// out some of its pilots, which nobody but its managers can read.
/// </summary>
/// <param name="Pilot">Null if it is not known.</param>
/// <param name="Holders">Who holds which system. Null if it is not known.</param>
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
