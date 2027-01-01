using System.Collections.Immutable;
using SMTx.Core.Characters;
using SMTx.Core.Kills;
using SMTx.Core.Maps;

namespace SMTx.Core.Tests.Kills;

public sealed class KillPictureTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 20, 0, 0, TimeSpan.Zero);
    private static readonly SystemId A = new(30_000_001), B = new(30_000_002), C = new(30_000_003);
    private static long _id;

    [Fact]
    public void Counts_ships_and_pods_that_are_recent_and_not_by_computer_players()
    {
        var picture = Create(Make(5, A), Make(6, A, traits: KillTraits.Pod), Make(7, A, traits: KillTraits.Npc), Make(40, A), Make(1, B));

        Assert.Equal(new SystemKills(1, 1, Now.AddMinutes(-5)), picture.Systems[A]);
        Assert.Equal([B, A, A], picture.Kills.Select(kill => kill.System));
    }

    [Fact]
    public void Two_victims_at_one_gate_within_half_an_hour_are_a_camp()
    {
        Assert.Empty(Create(Make(5, A, B, victim: 1), Make(9, A, C, victim: 2)).Camps); // at two different gates
        Assert.Empty(Create(Make(5, A, B, victim: 1), Make(31, A, B, victim: 2)).Camps); // too long ago
        Assert.Empty(Create(Make(5, A, B, victim: 1), Make(6, A, B, victim: 1, traits: KillTraits.Pod)).Camps); // one pilot, twice
        Assert.Empty(Create(Make(5, A, null, victim: 1), Make(6, A, null, victim: 2)).Camps); // not at a gate

        var camp = Assert.Single(Create(Make(5, A, B, victim: 1, pilots: [1, 2], traits: KillTraits.Bubbles), Make(25, A, B, victim: 2, pilots: [2, 3])).Camps);
        Assert.Equal(new GateCamp(A, B, 2, 3, Now.AddMinutes(-5), HasSmartbombs: false, HasBubbles: true), camp);
    }

    [Fact]
    public void One_kill_by_four_pilots_is_a_camp_for_a_quarter_of_an_hour()
    {
        Assert.Single(Create(Make(14, A, B, pilots: [1, 2, 3, 4])).Camps);
        Assert.Empty(Create(Make(16, A, B, pilots: [1, 2, 3, 4])).Camps);
        Assert.Empty(Create(Make(14, A, B, pilots: [1, 2, 3])).Camps);
    }

    [Fact]
    public void The_same_pilots_in_several_systems_are_a_gang_on_its_way()
    {
        var gang = Assert.Single(Create(Make(30, A, pilots: [1, 2, 3]), Make(20, B, pilots: [1, 2, 9]), Make(19, B, pilots: [2, 3]), Make(5, C, pilots: [3, 9])).Gangs);

        Assert.Equal([A, B, C], gang.Path.Select(stop => stop.System));
        Assert.Equal((4, 4, Now.AddMinutes(-5), C), (gang.Pilots, gang.Kills, gang.Last, gang.System));
    }

    [Fact]
    public void Strangers_one_place_and_old_kills_make_no_gang()
    {
        Assert.Empty(Create(Make(9, A, pilots: [1, 2]), Make(5, B, pilots: [3, 4])).Gangs);
        Assert.Empty(Create(Make(9, A, pilots: [1, 2]), Make(5, A, pilots: [1, 2])).Gangs);
        Assert.Empty(Create(Make(9, A, pilots: [1, 2]), Make(5, B, pilots: [1])).Gangs); // a single pilot could be anybody
        Assert.Empty(Create(Make(9, A, pilots: [1, 2, 3, 4, 5, 6]), Make(5, B, pilots: [1, 2, 7, 8, 9])).Gangs); // only two of five
        Assert.Empty(Create(Make(40, A, pilots: [1, 2]), Make(21, B, pilots: [1, 2])).Gangs);
    }

    [Fact]
    public void Shows_the_past_as_it_was_known_then()
    {
        Kill[] kills = [Make(50, A, B, victim: 1), Make(45, A, B, victim: 2), Make(5, C)];

        var past = KillPicture.Create(kills, Now.AddMinutes(-40), TimeSpan.FromMinutes(30));

        Assert.Equal([A], past.Systems.Keys);
        Assert.Single(past.Camps);
        Assert.Empty(Create(kills).Camps);
    }

    [Fact]
    public void The_log_keeps_each_kill_once_and_for_two_hours()
    {
        var log = new KillLog();
        var kill = Make(5, A);

        Assert.Single(log.Add([kill, kill, Make(121, A)], Now));
        Assert.Empty(log.Add([kill], Now));
        Assert.False(log.Forget(Now.AddMinutes(114)));
        Assert.True(log.Forget(Now.AddMinutes(115)));
        Assert.Empty(log.All);
    }

    private static KillPicture Create(params Kill[] kills) => KillPicture.Create(kills, Now, TimeSpan.FromMinutes(30));

    private static Kill Make(double minutesAgo, SystemId system, SystemId? gate = null, long victim = 100, int[]? pilots = null, KillTraits traits = KillTraits.None) => new(
        ++_id, Now.AddMinutes(-minutesAgo), system, gate, new(new(victim), null, null, null, null), null, [.. (pilots ?? [1]).Select(pilot => new CharacterId(pilot))], 1, 0, traits);
}
