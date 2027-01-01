using System.Collections.Frozen;
using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Universe;

/// <summary>The four kinds of metaliminal storms. Each makes ships weaker against one type of damage.</summary>
public enum StormKind
{
    /// <summary>Weaker against electromagnetic damage.</summary>
    Electric,

    /// <summary>Weaker against kinetic damage.</summary>
    Exotic,

    /// <summary>Weaker against explosive damage.</summary>
    Gamma,

    /// <summary>Weaker against thermal damage.</summary>
    Plasma,
}

/// <param name="Center">Where the storm is strongest. It moves every day or two.</param>
/// <param name="Since">When the storm was first seen there.</param>
public sealed record Storm(StormKind Kind, SystemId Center, DateTimeOffset Since);

/// <summary>The effect of a storm in one system.</summary>
/// <param name="Jumps">The distance to the storm's centre.</param>
public readonly record struct StormEffect(Storm Storm, int Jumps)
{
    /// <summary>The full effects apply in the centre and next to it.</summary>
    public bool IsStrong => Jumps <= StormList.StrongJumps;
}

/// <param name="Effects">Strongest first, for each system that a storm reaches.</param>
public sealed record StormList(DateTimeOffset Time, ImmutableArray<Storm> Storms, FrozenDictionary<SystemId, ImmutableArray<StormEffect>> Effects)
{
    public const int StrongJumps = 1, WeakJumps = 3;

    /// <summary>Works out how far the storms reach, by stargate and across region borders.</summary>
    public static StormList Create(DateTimeOffset time, IEnumerable<Storm> storms, JumpMap jumps)
    {
        ImmutableArray<Storm> all = [.. storms.OrderBy(storm => storm.Kind).ThenBy(storm => storm.Center.Value)];
        return new(time, all, all.SelectMany(storm => jumps.Within(storm.Center, WeakJumps).Select(place => (System: place.Key, Effect: new StormEffect(storm, place.Value))))
            .GroupBy(place => place.System).ToFrozenDictionary(group => group.Key, group => group.Select(place => place.Effect).OrderBy(effect => effect.Jumps).ToImmutableArray()));
    }
}
