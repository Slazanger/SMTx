using System.Collections.Frozen;
using SMTx.Core.Factions;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;
using SMTx.Core.Universe;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Universe;

public sealed class WorldTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 20, 0, 0, TimeSpan.Zero);
    private static readonly SystemId A = new(30_000_001), B = new(30_000_002);

    [Fact]
    public void The_change_of_NPC_kills_needs_two_counts_an_hour_apart()
    {
        var history = new NpcKillHistory();
        history.Add(Sample(0, (A, 100)));
        Assert.Null(history.Change);

        history.Add(Sample(20, (A, 500))); // the server updated its count too soon
        Assert.Null(history.Change);

        history.Add(Sample(65, (A, 80), (B, 7)));
        Assert.Equal([(A, -420), (B, 7)], history.Change!.OrderBy(change => change.Key.Value).Select(change => (change.Key, change.Value)));

        history.Add(Sample(65 + 101, (A, 90))); // the app was closed in the meantime
        Assert.Null(history.Change);
        Assert.Single(history.Samples);
    }

    [Fact]
    public void Systems_that_go_quiet_lose_all_their_kills()
    {
        var history = new NpcKillHistory();
        history.Add(Sample(60, (B, 7)));
        history.Add(Sample(0, (A, 100), (B, 7))); // in any order
        Assert.Equal([(A, -100)], history.Change!.Select(change => (change.Key, change.Value)));
    }

    [Theory]
    [InlineData(-31, Vulnerability.No)]
    [InlineData(-30, Vulnerability.Soon)]
    [InlineData(0, Vulnerability.Now)]
    [InlineData(179, Vulnerability.Now)]
    [InlineData(180, Vulnerability.No)] // SMT says "soon" forever after the end
    public void A_hub_is_vulnerable_only_in_its_window(double minutes, Vulnerability expected) =>
        Assert.Equal(expected, new SystemClaim(A, VulnerableFrom: Now, VulnerableUntil: Now.AddHours(3)).VulnerabilityAt(Now.AddMinutes(minutes)));

    [Fact]
    public void The_front_is_where_enemies_meet_and_command_operations_are_behind_it()
    {
        var map = ShippedMap.Load();
        var tama = map.Systems.Single(system => system.Name.English == "Tama").Id;
        var next = map.Gates.Where(gate => gate.A == tama || gate.B == tama).Select(gate => gate.A == tama ? gate.B : gate.A).ToList();
        var behind = map.Gates.Where(gate => gate.A == next[0] || gate.B == next[0]).Select(gate => gate.A == next[0] ? gate.B : gate.A).First(system => system != tama && !next.Contains(system));

        var war = FactionWar.Create(Now, [System(tama, FactionWar.Gallente), System(next[0], FactionWar.Caldari), System(behind, FactionWar.Caldari)], map);
        Assert.Equal([WarPosition.Frontline, WarPosition.Frontline, WarPosition.CommandOperations], [war.Systems[tama].Position, war.Systems[next[0]].Position, war.Systems[behind].Position]);

        // Amarr and Caldari are on the same side.
        war = FactionWar.Create(Now, [System(tama, FactionWar.Amarr), System(next[0], FactionWar.Caldari)], map);
        Assert.All(war.Systems.Values, system => Assert.Equal(WarPosition.Rearguard, system.Position));

        static WarSystem System(SystemId id, FactionId occupier) => new(id, occupier, occupier, Contest.Contested, 750, 3000, WarPosition.Rearguard);
    }

    [Theory]
    [InlineData("Alparena", 500001, WarPosition.Frontline)] // held by the Caldari, with a gate to Placid
    [InlineData("Alparena", 500004, WarPosition.Rearguard)]
    [InlineData("Evati", 500003, WarPosition.Frontline)] // held by the Amarr, with a gate to Metropolis
    public void Space_of_the_enemy_outside_the_warzone_is_a_front_too(string name, int occupier, WarPosition expected)
    {
        var map = ShippedMap.Load();
        var war = FactionWar.Create(Now, [.. map.Warzones.SelectMany(zone => zone.Places).Where(place => place.IsInside)
            .Select(place => new WarSystem(place.System, new(occupier), new(occupier), Contest.Uncontested, 0, 3000, WarPosition.Rearguard))], map);

        Assert.Equal(expected, war.Systems.Values.Single(system => map[system.System].Name.English == name).Position);
    }

    [Fact]
    public void Standings_take_the_nearest_opinion_and_the_alliance_before_the_corporation()
    {
        var standings = new Standings(new(new(10), new(20)), [new(1, -10)], [new(1, 5), new(2, 5)], [new(2, -5), new(3, -5)]);

        Assert.Equal([-10, 5, -5, 10, 10, null, 5, -5],
        [
            standings.Of(new(1), null), standings.Of(new(2), null), standings.Of(null, new(3)), standings.Of(new(20), null), standings.Of(null, new(10)),
            standings.Of(new(99), new(98)), standings.Of(new(99), new(2)), standings.Of(new(3), new(2)),
        ]);
        Assert.Equal([StandingLevel.Terrible, StandingLevel.Bad, StandingLevel.Neutral, StandingLevel.Neutral, StandingLevel.Good, StandingLevel.Excellent],
            new double?[] { -10, -5, 0, null, 5, 10 }.Select(Standings.LevelOf));
    }

    private static NpcKillSample Sample(double minutes, params (SystemId System, int Kills)[] kills) =>
        new(Now.AddMinutes(minutes), kills.ToFrozenDictionary(pair => pair.System, pair => pair.Kills));
}
