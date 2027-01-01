using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.Core.Sources;
using SMTx.Map;

namespace SMTx.App.World;

/// <summary>Everything that a map can show, each defined once. A new one needs an entry here, the method that the entry refers to, and its texts.</summary>
public sealed partial class ValueCalculator
{
    // In the order in which the player sees them. The first one is also used for kinds without an entry, such as the distances that only overlays show.
    private static readonly ValueInfo[] AllValues =
    [
        new(ValueKind.Security, () => Strings.ValueSecurity, () => Strings.ValueSecurityHint, _ => WorldParts.None, _ => []),
        new(ValueKind.Intel, () => Strings.ValueIntel, () => Strings.ValueIntelHint, calculator => calculator.HasKills ? WorldParts.None : WorldParts.Activity,
            calculator => calculator.KillValues(), calculator => calculator.KillTotals(), calculator => calculator.HasKills && calculator.StateOf(WorldSource.Kills) == SourceState.Unavailable ? Strings.ValueKillsMissing : null),
        new(ValueKind.Ratting, () => Strings.ValueRatting, () => Strings.ValueRattingHint, _ => WorldParts.Activity, calculator => calculator.RattingValues(), calculator => calculator.Sum(calculator.Active(system => system.NpcKills))),
        new(ValueKind.Travel, () => Strings.ValueTravel, () => Strings.ValueTravelHint, _ => WorldParts.Activity, calculator => calculator.JumpValues(), calculator => calculator.Sum(calculator.Active(system => system.Jumps))),
        new(ValueKind.Sovereignty, () => Strings.ValueSovereignty, () => Strings.ValueSovereigntyHint, _ => WorldParts.Sovereignty, calculator => calculator.DefenceValues(), calculator => calculator.LargestOwners(calculator.Claims)),
        new(ValueKind.Owner, () => Strings.BackgroundOwner, () => Strings.BackgroundOwnerHint, _ => WorldParts.Sovereignty, calculator => calculator.OwnerValues(), calculator => calculator.LargestOwners(calculator.Owned())),
        new(ValueKind.Standings, () => Strings.BackgroundStandings, () => Strings.BackgroundStandingsHint, _ => WorldParts.Sovereignty | WorldParts.Standings, calculator => calculator.StandingValues()),
        new(ValueKind.War, () => Strings.ValueWar, () => Strings.ValueWarHint, _ => WorldParts.War, calculator => calculator.WarValues()),
        new(ValueKind.Insurgency, () => Strings.ValueInsurgency, () => Strings.ValueInsurgencyHint, _ => WorldParts.Insurgencies, calculator => calculator.CorruptionValues()),
        new(ValueKind.Upgrades, () => Strings.ValueUpgrades, () => Strings.ValueUpgradesHint, _ => WorldParts.Hubs, calculator => calculator.UpgradeValues(),
            Problem: calculator => calculator.HasUpgrades ? null : Strings.ValueNoUpgrades),
    ];

    private static readonly BackgroundInfo[] AllBackgrounds =
    [
        new(BackgroundKind.None, () => Strings.BackgroundNone, () => Strings.BackgroundNoneHint, WorldParts.None, _ => []),
        new(BackgroundKind.Owner, () => Strings.BackgroundOwner, () => Strings.BackgroundOwnerHint, WorldParts.Sovereignty, calculator => calculator.OwnerBackground()),
        new(BackgroundKind.Standings, () => Strings.BackgroundStandings, () => Strings.BackgroundStandingsHint, WorldParts.Sovereignty | WorldParts.Standings, calculator => calculator.StandingBackground()),
        new(BackgroundKind.Timers, () => Strings.BackgroundTimers, () => Strings.BackgroundTimersHint, WorldParts.Sovereignty | WorldParts.Campaigns, calculator => calculator.TimerBackground()),
        new(BackgroundKind.Incursions, () => Strings.BackgroundIncursions, () => Strings.BackgroundIncursionsHint, WorldParts.Incursions, calculator => calculator.IncursionBackground()),
        new(BackgroundKind.NpcChange, () => Strings.BackgroundNpcChange, () => Strings.BackgroundNpcChangeHint, WorldParts.Activity, calculator => calculator.NpcChangeBackground(),
            calculator => calculator.KnowsNpcChange ? null : Strings.ValueNeedsHour),
        new(BackgroundKind.Occupier, () => Strings.BackgroundOccupier, () => Strings.BackgroundOccupierHint, WorldParts.War, calculator => calculator.OccupierBackground()),
        new(BackgroundKind.Storms, () => Strings.Storms, () => Strings.BackgroundStormsHint, WorldParts.Storms, calculator => calculator.StormBackground()),
    ];

    /// <summary>Every value, by its name in the player's language.</summary>
    public static IReadOnlyList<Choice<ValueKind>> Kinds => [.. AllValues.Select(value => new Choice<ValueKind>(value.Kind, value.Name()))];

    /// <summary>Every background, by its name in the player's language.</summary>
    public static IReadOnlyList<Choice<BackgroundKind>> Backgrounds => [.. AllBackgrounds.Select(background => new Choice<BackgroundKind>(background.Kind, background.Name()))];

    /// <summary>What the values mean.</summary>
    public static string HintOf(ValueKind kind) => InfoOf(kind).Hint();

    /// <summary>What the background colours mean.</summary>
    public static string HintOf(BackgroundKind kind) => InfoOf(kind).Hint();

    private static ValueInfo InfoOf(ValueKind kind) => AllValues.FirstOrDefault(value => value.Kind == kind) ?? AllValues[0];

    private static BackgroundInfo InfoOf(BackgroundKind kind) => AllBackgrounds.FirstOrDefault(background => background.Kind == kind) ?? AllBackgrounds[0];

    /// <summary>A kind of value that can be shown on each system.</summary>
    /// <param name="Name">A function, because the player can switch languages.</param>
    /// <param name="Needs">The data that it requires.</param>
    /// <param name="Values">Systems where the value is zero or normal are left out.</param>
    /// <param name="Totals">One for each constellation. Null if totals would be meaningless.</param>
    /// <param name="Problem">Why it is unavailable even though all the data it needs is there. Null if that cannot happen.</param>
    private sealed record ValueInfo(
        ValueKind Kind, Func<string> Name, Func<string> Hint, Func<ValueCalculator, WorldParts> Needs, Func<ValueCalculator, IEnumerable<SystemValue>> Values, Func<ValueCalculator, IEnumerable<ConstellationTotal>>? Totals = null,
        Func<ValueCalculator, string?>? Problem = null);

    /// <summary>A kind of background behind the systems.</summary>
    /// <param name="Marks">If there are several for one system, the first one is used.</param>
    private sealed record BackgroundInfo(BackgroundKind Kind, Func<string> Name, Func<string> Hint, WorldParts Needs, Func<ValueCalculator, IEnumerable<BackgroundMark>> Marks, Func<ValueCalculator, string?>? Problem = null);
}
