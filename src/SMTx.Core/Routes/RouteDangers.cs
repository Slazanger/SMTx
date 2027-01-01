using System.Collections.Frozen;
using System.Collections.Immutable;
using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Universe;

namespace SMTx.Core.Routes;

[Flags]
public enum DangerKinds
{
    None = 0,

    /// <summary>Somebody is probably waiting at the gate that the route uses.</summary>
    Camp = 1,

    /// <summary>Somebody is probably waiting at another gate in the system.</summary>
    CampNearby = 2,

    /// <summary>A gang was last seen there.</summary>
    Gang = 4,

    /// <summary>Hostiles were reported there in an intel channel.</summary>
    Hostiles = 8,

    /// <summary>Many ships were destroyed there recently.</summary>
    Kills = 16,
}

/// <param name="Weight">How many jumps a detour around this danger may cost.</param>
/// <param name="Kills">Ships and pods destroyed there recently.</param>
public readonly record struct Danger(DangerKinds Kinds, int Weight, int Kills);

/// <summary>Current known dangers, worked out from kills and intel. All of it is a guess.</summary>
public sealed class RouteDangers
{
    /// <summary>A system with at least this many kills is a danger.</summary>
    public const int ManyKills = 5;

    private const int CampWeight = 30, CampNearbyWeight = 5, GangWeight = 15, HostilesWeight = 15, MostKillsWeight = 15;

    private readonly FrozenDictionary<SystemId, Danger> _systems;
    private readonly FrozenSet<(SystemId System, SystemId Gate)> _camps;

    private RouteDangers(FrozenDictionary<SystemId, Danger> systems, FrozenSet<(SystemId, SystemId)> camps) => (_systems, _camps) = (systems, camps);

    public static RouteDangers None { get; } = new(FrozenDictionary<SystemId, Danger>.Empty, []);

    /// <param name="hostiles">Systems where hostiles were reported and that nobody has reported clear.</param>
    /// <param name="activity">EVE's own count for the last hour, used when the kills themselves are not known. Null if they are.</param>
    public static RouteDangers Create(KillPicture kills, IEnumerable<SystemId> hostiles, ActivitySnapshot? activity = null)
    {
        var found = new Dictionary<SystemId, Danger>();
        foreach (var camp in kills.Camps.DistinctBy(camp => camp.System))
        {
            Add(camp.System, DangerKinds.CampNearby, CampNearbyWeight);
        }

        foreach (var gang in kills.Gangs.DistinctBy(gang => gang.System))
        {
            Add(gang.System, DangerKinds.Gang, GangWeight);
        }

        foreach (var system in hostiles.Distinct())
        {
            Add(system, DangerKinds.Hostiles, HostilesWeight);
        }

        foreach (var (system, count) in activity is null ? kills.Systems.Select(system => (system.Key, system.Value.All)) : activity.Systems.Select(system => (system.Key, system.Value.ShipKills + system.Value.PodKills)))
        {
            if (count >= ManyKills)
            {
                Add(system, DangerKinds.Kills, Math.Min(count, MostKillsWeight));
            }

            if (count > 0)
            {
                found[system] = found.GetValueOrDefault(system) with { Kills = count };
            }
        }

        return new RouteDangers(found.ToFrozenDictionary(), kills.Camps.Select(camp => (camp.System, camp.Gate)).ToFrozenSet());

        void Add(SystemId system, DangerKinds kind, int weight)
        {
            var before = found.GetValueOrDefault(system);
            found[system] = before with { Kinds = before.Kinds | kind, Weight = before.Weight + weight };
        }
    }

    /// <summary>The danger in the system that a link leads to, and at the gates on both of its ends.</summary>
    public Danger Of(TravelLink link)
    {
        var danger = _systems.GetValueOrDefault(link.To);
        return link.Kind == LinkKind.Stargate && (_camps.Contains((link.From, link.To)) || _camps.Contains((link.To, link.From)))
            ? danger with { Kinds = (danger.Kinds & ~DangerKinds.CampNearby) | DangerKinds.Camp, Weight = danger.Weight + CampWeight }
            : danger;
    }

    /// <summary>The known danger in a system, however a ship gets there.</summary>
    public Danger Of(SystemId system) => _systems.GetValueOrDefault(system);

    public int WeightOf(Route route) => route.Steps.Sum(step => step.By is { } link ? Of(link).Weight : 0);
}
