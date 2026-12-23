using System.Collections.Frozen;

namespace SMTx.Core.Ships;

/// <summary>Knows ships by their ID, and which of them matter for judging a kill.</summary>
public sealed class ShipKinds(ShipData data)
{
    // The capsule and the golden one.
    private static readonly FrozenSet<int> Pods = new[] { 670, 33328 }.ToFrozenSet();

    // Interdictors launch bubbles and heavy interdictors are one.
    private static readonly FrozenSet<string> BubbleClasses = new[] { "Interdictor", "Heavy Interdiction Cruiser" }.ToFrozenSet();

    private readonly FrozenDictionary<int, Ship> _ships = data.Ships.ToFrozenDictionary(ship => ship.Id.Value);
    private readonly FrozenSet<int> _smartbombs = data.Smartbombs.ToFrozenSet();

    public Ship? Find(ShipId id) => _ships.GetValueOrDefault(id.Value);

    public static bool IsPod(ShipId id) => Pods.Contains(id.Value);

    public bool MakesBubbles(ShipId id) => Find(id) is { } ship && BubbleClasses.Contains(ship.Class.English);

    public bool IsSmartbomb(int type) => _smartbombs.Contains(type);
}
