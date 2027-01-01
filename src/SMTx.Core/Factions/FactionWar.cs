using System.Collections.Frozen;
using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Factions;

public enum Contest
{
    Uncontested,
    Contested,

    /// <summary>The attackers have all the points and can take the system.</summary>
    Vulnerable,
    Captured,
}

/// <summary>How close a system is to the enemy. EVE gives more points for fighting at the front.</summary>
public enum WarPosition
{
    /// <summary>Next to an enemy system, in the warzone or outside it.</summary>
    Frontline,

    /// <summary>Next to the frontline.</summary>
    CommandOperations,

    Rearguard,
}

/// <param name="Occupier">The faction that holds the system now.</param>
/// <param name="Points">Points won by the attackers, out of the threshold.</param>
public sealed record WarSystem(SystemId System, FactionId Owner, FactionId Occupier, Contest Contest, int Points, int Threshold, WarPosition Position)
{
    /// <summary>From 0 to 1.</summary>
    public double Progress => Threshold > 0 ? Math.Clamp((double)Points / Threshold, 0, 1) : 0;
}

public sealed record FactionWar(DateTimeOffset Time, FrozenDictionary<SystemId, WarSystem> Systems)
{
    public static readonly FactionId Caldari = new(500001), Minmatar = new(500002), Amarr = new(500003), Gallente = new(500004);

    public static bool AreEnemies(FactionId a, FactionId b) =>
        (a, b) == (Caldari, Gallente) || (a, b) == (Gallente, Caldari) || (a, b) == (Amarr, Minmatar) || (a, b) == (Minmatar, Amarr);

    /// <summary>Works out the position of every system, which the server does not provide. A gate between two warzones does not make a frontline.</summary>
    public static FactionWar Create(DateTimeOffset time, IReadOnlyCollection<WarSystem> systems, MapData map)
    {
        var all = systems.ToDictionary(system => system.System);
        var next = new Dictionary<SystemId, List<SystemId>>();
        var empires = map.Factions.ToDictionary(faction => faction.Name.English, faction => faction.Id);
        var front = new HashSet<SystemId>();
        foreach (var gate in map.Gates)
        {
            if (all.ContainsKey(gate.A) && all.ContainsKey(gate.B))
            {
                Neighbours(gate.A).Add(gate.B);
                Neighbours(gate.B).Add(gate.A);
            }

            // A system next to enemy space that cannot be captured is a frontline too, such as where Placid meets Alparena. EVE's website agrees.
            AddIfAtBorder(gate.A, gate.B);
            AddIfAtBorder(gate.B, gate.A);
        }

        front.UnionWith(all.Values.Where(system => Neighbours(system.System).Any(other => AreEnemies(system.Occupier, all[other].Occupier))).Select(system => system.System));
        return new FactionWar(time, all.Values.Select(system => system with
        {
            Position = front.Contains(system.System) ? WarPosition.Frontline
                : Neighbours(system.System).Any(other => front.Contains(other) && all[other].Occupier == system.Occupier) ? WarPosition.CommandOperations
                : WarPosition.Rearguard,
        }).ToFrozenDictionary(system => system.System));

        void AddIfAtBorder(SystemId system, SystemId beyond)
        {
            if (all.TryGetValue(system, out var held) && !all.ContainsKey(beyond) && map.Find(beyond) is { } outside
                && map[outside.Region].Faction is { } owner && empires.TryGetValue(owner.English, out var empire) && AreEnemies(held.Occupier, empire))
            {
                front.Add(system);
            }
        }

        List<SystemId> Neighbours(SystemId system) => next.TryGetValue(system, out var list) ? list : next[system] = [];
    }
}

public enum IncursionState
{
    Established,
    Mobilizing,
    Withdrawing,
}

/// <summary>Sansha's Nation, or another faction, is occupying a constellation.</summary>
/// <param name="Influence">From 0 to 1. The higher it is, the weaker players' ships are there.</param>
public sealed record Incursion(
    ConstellationId Constellation, SystemId Staging, ImmutableArray<SystemId> Systems, IncursionState State, double Influence, bool HasBoss, FactionId Faction);

public sealed record IncursionList(DateTimeOffset Time, ImmutableArray<Incursion> Incursions);

/// <summary>The progress of the pirates and the empire in one system of an insurgency.</summary>
/// <param name="Corruption">In percent, for the pirates.</param>
/// <param name="CorruptionStage">From 0 to 5.</param>
/// <param name="Suppression">In percent, for the empire.</param>
public sealed record InsurgencySystem(SystemId System, double Corruption, int CorruptionStage, double Suppression, int SuppressionStage);

/// <param name="Origin">The system where the pirates have their base.</param>
/// <param name="CorruptionGoal">The number of systems that the pirates need at the last stage to win.</param>
public sealed record Insurgency(int Id, FactionId Pirates, SystemId Origin, ImmutableArray<InsurgencySystem> Systems, int CorruptionGoal, int SuppressionGoal, DateTimeOffset? Start);

public sealed record InsurgencyList(DateTimeOffset Time, ImmutableArray<Insurgency> Insurgencies);
