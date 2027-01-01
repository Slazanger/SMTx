using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Core.Universe;

namespace SMTx.App.Details;

/// <summary>One number from the last hour reported by EVE.</summary>
/// <param name="Change">The difference from the hour before. Null if that is unknown.</param>
public sealed record Metric(string Name, string Value, string? Change = null)
{
    /// <summary>The text read by a screen reader.</summary>
    public override string ToString() => $"{Name}: {Value}{(Change is null ? "" : $" ({Change})")}";
}

/// <summary>EVE's activity figures for the system over one hour.</summary>
public sealed class SystemHour(MapWorkspace maps, WorldData world, Navigation navigation) : DetailsPart(maps, navigation)
{
    /// <summary>EVE's activity figures for one hour. Empty while they are unknown.</summary>
    public IReadOnlyList<Metric> Metrics => System is { } system && world.Activity is { } activity ? Keep(MetricsOf(system, activity[system.Id])) : [];

    /// <summary>The hour that the figures are for.</summary>
    public string? Time => world.Activity is { } activity ? Strings.Format(Strings.CountedAt, WorldText.Eve(activity.Time)) : null;

    /// <summary>Why there are no figures. Null if there are.</summary>
    public string? Missing => world.Activity is null ? WorldText.WhyUnknown(world) : null;

    private IEnumerable<Metric> MetricsOf(SolarSystem system, SystemActivity hour)
    {
        yield return new(Strings.ValueTravel, FormatNumber(hour.Jumps));
        yield return new(Strings.ShipLosses, FormatNumber(hour.ShipKills));
        yield return new(Strings.PodLosses, FormatNumber(hour.PodKills));
        yield return new(Strings.ValueRatting, FormatNumber(hour.NpcKills), world.NpcChange?.GetValueOrDefault(system.Id) is { } change ? Strings.Format(Strings.ChangeShort, WorldText.Signed(change)) : null);

        static string FormatNumber(int number) => number.ToString("N0", Strings.Culture);
    }
}
