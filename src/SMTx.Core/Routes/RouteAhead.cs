using System.Collections.Immutable;

namespace SMTx.Core.Routes;

public enum DangerLevel
{
    /// <summary>Nothing is known. That does not mean that it is safe.</summary>
    None,

    /// <summary>Somebody probably waits in the system, but not where the route comes through.</summary>
    Some,

    High,
}

/// <param name="By">How the ship gets there.</param>
public readonly record struct AheadStep(Maps.SystemId System, TravelLink By, Danger Danger, bool IsStop)
{
    public DangerLevel Level => Danger.Kinds switch
    {
        DangerKinds.None => DangerLevel.None,
        DangerKinds.CampNearby => DangerLevel.Some,
        _ => DangerLevel.High,
    };
}

/// <summary>What waits on the rest of a route, in the order in which the ship comes there.</summary>
public sealed record RouteAhead(ImmutableArray<AheadStep> Steps)
{
    public static RouteAhead None { get; } = new([]);

    /// <summary>After how many jumps the first danger comes, or the first lesser one if there is nothing worse on the whole way. Null if none is known.</summary>
    public int? FirstDanger => First(DangerLevel.High) ?? First(DangerLevel.Some);

    public static RouteAhead Of(Route route, RouteDangers dangers) =>
        new([.. route.Steps.Where(step => step.By is not null).Select(step => new AheadStep(step.System, step.By!.Value, dangers.Of(step.By.Value), step.IsStop))]);

    private int? First(DangerLevel level) => Steps.Select((step, index) => (step, index)).Where(ahead => ahead.step.Level == level).Select(ahead => (int?)ahead.index + 1).FirstOrDefault();

    public bool Equals(RouteAhead? other) => other is not null && Steps.SequenceEqual(other.Steps);

    public override int GetHashCode() => Steps.Length;
}
