using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Universe;

namespace SMTx.App.Details;

/// <summary>One number of the hour that EVE counted last.</summary>
/// <param name="Change">How it was different an hour before. Null if that is not known.</param>
public sealed record Metric(string Name, string Value, string? Change = null)
{
    /// <summary>What a screen reader says.</summary>
    public override string ToString() => $"{Name}: {Value}{(Change is null ? "" : $" ({Change})")}";
}

/// <summary>What EVE counted in the system in one hour.</summary>
public sealed class SystemHour(MapWorkspace maps, WorldData world, Navigation navigation) : DetailsPart(maps, navigation)
{
    /// <summary>What EVE counted in one hour. Empty while that is not known.</summary>
    public IReadOnlyList<Metric> Metrics => System is { } system && world.Activity is { } activity ? Keep(MetricsOf(system, activity[system.Id])) : [];

    /// <summary>Which hour that was.</summary>
    public string? Time => world.Activity is { } activity ? Strings.Format(Strings.CountedAt, WorldText.Eve(activity.Time)) : null;

    /// <summary>Why there are no numbers. Null if there are.</summary>
    public string? Missing => world.Activity is null ? WorldText.WhyUnknown(world) : null;

    private IEnumerable<Metric> MetricsOf(SolarSystem system, SystemActivity hour)
    {
        yield return new(Strings.LensTravel, Say(hour.Jumps));
        yield return new(Strings.ShipLosses, Say(hour.ShipKills));
        yield return new(Strings.PodLosses, Say(hour.PodKills));
        yield return new(Strings.LensRatting, Say(hour.NpcKills), world.NpcChange?.GetValueOrDefault(system.Id) is { } change ? Strings.Format(Strings.ChangeShort, WorldText.Signed(change)) : null);

        static string Say(int number) => number.ToString("N0", Strings.Culture);
    }
}
