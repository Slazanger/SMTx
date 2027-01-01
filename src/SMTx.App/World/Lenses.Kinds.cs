using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.Core.Sources;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>Everything that a map can show, each described once. A new one needs its entry here, the method that it names, and its texts.</summary>
public sealed partial class Lenses
{
    // In the order in which the player chooses. The first one also stands for what has no entry, such as the distances that only overlays show.
    private static readonly ValueInfo[] AllValues =
    [
        new(LensKind.Security, () => Strings.LensSecurity, () => Strings.LensSecurityHint, _ => WorldParts.None, _ => []),
        new(LensKind.Intel, () => Strings.LensIntel, () => Strings.LensIntelHint, lenses => lenses.HasKills ? WorldParts.None : WorldParts.Activity,
            lenses => lenses.KillValues(), lenses => lenses.KillTotals(), lenses => lenses.HasKills && lenses.StateOf(WorldSource.Kills) == SourceState.Unavailable ? Strings.LensKillsMissing : null),
        new(LensKind.Ratting, () => Strings.LensRatting, () => Strings.LensRattingHint, _ => WorldParts.Activity, lenses => lenses.RattingValues(), lenses => lenses.Sum(lenses.Active(system => system.NpcKills))),
        new(LensKind.Travel, () => Strings.LensTravel, () => Strings.LensTravelHint, _ => WorldParts.Activity, lenses => lenses.JumpValues(), lenses => lenses.Sum(lenses.Active(system => system.Jumps))),
        new(LensKind.Sovereignty, () => Strings.LensSovereignty, () => Strings.LensSovereigntyHint, _ => WorldParts.Sovereignty, lenses => lenses.DefenceValues(), lenses => lenses.LargestOwners(lenses.Claims)),
        new(LensKind.Owner, () => Strings.GroundOwner, () => Strings.GroundOwnerHint, _ => WorldParts.Sovereignty, lenses => lenses.OwnerValues(), lenses => lenses.LargestOwners(lenses.Owned())),
        new(LensKind.Standings, () => Strings.GroundStandings, () => Strings.GroundStandingsHint, _ => WorldParts.Sovereignty | WorldParts.Standings, lenses => lenses.StandingValues()),
        new(LensKind.War, () => Strings.LensWar, () => Strings.LensWarHint, _ => WorldParts.War, lenses => lenses.WarValues()),
        new(LensKind.Insurgency, () => Strings.LensInsurgency, () => Strings.LensInsurgencyHint, _ => WorldParts.Insurgencies, lenses => lenses.CorruptionValues()),
        new(LensKind.Upgrades, () => Strings.LensUpgrades, () => Strings.LensUpgradesHint, _ => WorldParts.Hubs, lenses => lenses.UpgradeValues(),
            Problem: lenses => lenses.HasUpgrades ? null : Strings.LensNoUpgrades),
    ];

    private static readonly GroundInfo[] AllGrounds =
    [
        new(GroundKind.None, () => Strings.GroundNone, () => Strings.GroundNoneHint, WorldParts.None, _ => []),
        new(GroundKind.Owner, () => Strings.GroundOwner, () => Strings.GroundOwnerHint, WorldParts.Sovereignty, lenses => lenses.OwnerGround()),
        new(GroundKind.Standings, () => Strings.GroundStandings, () => Strings.GroundStandingsHint, WorldParts.Sovereignty | WorldParts.Standings, lenses => lenses.StandingGround()),
        new(GroundKind.Timers, () => Strings.GroundTimers, () => Strings.GroundTimersHint, WorldParts.Sovereignty | WorldParts.Campaigns, lenses => lenses.TimerGround()),
        new(GroundKind.Incursions, () => Strings.GroundIncursions, () => Strings.GroundIncursionsHint, WorldParts.Incursions, lenses => lenses.IncursionGround()),
        new(GroundKind.NpcChange, () => Strings.GroundNpcChange, () => Strings.GroundNpcChangeHint, WorldParts.Activity, lenses => lenses.NpcChangeGround(),
            lenses => lenses.KnowsNpcChange ? null : Strings.LensNeedsHour),
        new(GroundKind.Occupier, () => Strings.GroundOccupier, () => Strings.GroundOccupierHint, WorldParts.War, lenses => lenses.OccupierGround()),
        new(GroundKind.Storms, () => Strings.Storms, () => Strings.GroundStormsHint, WorldParts.Storms, lenses => lenses.StormGround()),
    ];

    /// <summary>Every subject, by its name in the player's language.</summary>
    public static IReadOnlyList<Choice<LensKind>> Kinds => [.. AllValues.Select(value => new Choice<LensKind>(value.Kind, value.Name()))];

    /// <summary>Everything that can be under the systems, by its name in the player's language.</summary>
    public static IReadOnlyList<Choice<GroundKind>> Grounds => [.. AllGrounds.Select(ground => new Choice<GroundKind>(ground.Kind, ground.Name()))];

    /// <summary>What the values mean.</summary>
    public static string HintOf(LensKind kind) => InfoOf(kind).Hint();

    /// <summary>What the colours under the systems mean.</summary>
    public static string HintOf(GroundKind kind) => InfoOf(kind).Hint();

    private static ValueInfo InfoOf(LensKind kind) => AllValues.FirstOrDefault(value => value.Kind == kind) ?? AllValues[0];

    private static GroundInfo InfoOf(GroundKind kind) => AllGrounds.FirstOrDefault(ground => ground.Kind == kind) ?? AllGrounds[0];

    /// <summary>What the value on each system can be about.</summary>
    /// <param name="Name">A function, because the player can choose another language.</param>
    /// <param name="Needs">What has to be known for it.</param>
    /// <param name="Values">Systems where it is zero or normal are left out.</param>
    /// <param name="Totals">One for each constellation. Null if they would say nothing.</param>
    /// <param name="Problem">Why it is not there although all it needs is known. Null if there can be no such reason.</param>
    private sealed record ValueInfo(
        LensKind Kind, Func<string> Name, Func<string> Hint, Func<Lenses, WorldParts> Needs, Func<Lenses, IEnumerable<LensValue>> Values, Func<Lenses, IEnumerable<ConstellationTotal>>? Totals = null,
        Func<Lenses, string?>? Problem = null);

    /// <summary>What the ground under the systems can say.</summary>
    /// <param name="Marks">The first one counts where several are about one system.</param>
    private sealed record GroundInfo(GroundKind Kind, Func<string> Name, Func<string> Hint, WorldParts Needs, Func<Lenses, IEnumerable<GroundMark>> Marks, Func<Lenses, string?>? Problem = null);
}
