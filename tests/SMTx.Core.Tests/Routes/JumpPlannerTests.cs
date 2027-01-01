using System.Collections.Immutable;
using System.Globalization;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Tests.Shared;
using static SMTx.Core.Tests.Routes.SmtRoutes;

namespace SMTx.Core.Tests.Routes;

public sealed class JumpPlannerTests
{
    private static readonly MapData Map = ShippedMap.Load();
    private static readonly JumpPlanner Planner = new(Map);
    private static readonly ImmutableHashSet<SystemId> Nothing = [];

    [Theory]
    [InlineData(JumpClass.Supercapital, 5, 6)]
    [InlineData(JumpClass.Capital, 5, 7)]
    [InlineData(JumpClass.CommandCarrier, 5, 7.5)]
    [InlineData(JumpClass.LancerDreadnought, 5, 8)]
    [InlineData(JumpClass.BlackOps, 5, 8)]
    [InlineData(JumpClass.Industrial, 5, 10)]
    [InlineData(JumpClass.Industrial, 4, 9)]
    [InlineData(JumpClass.Supercapital, 3, 4.8)]
    [InlineData(JumpClass.Capital, 0, 3.5)]
    [InlineData(JumpClass.Ansiblex, 5, 5)]
    public void Ranges_are_those_of_the_ships(JumpClass ship, int skill, double range) => Assert.Equal(range, JumpDrive.Of(ship, skill).Range);

    [Fact]
    public void Routes_are_the_same_as_in_SMT()
    {
        var different = Of("capital").Where(route =>
        {
            var found = Planner.Plan(route.From, [route.To], new JumpDrive(double.Parse(route.Option, CultureInfo.InvariantCulture), 1), route.Extra.Length > 0 ? [Id(route.Extra)] : Nothing);
            return !(found.Unreachable is null ? found.Steps.Select(step => step.System) : []).SequenceEqual(route.Path);
        });
        Assert.Empty(different.Select(route => route.Text));
    }

    /// <summary>From SMT's own tests: every other system in range that is not in high security, Pochven or Zarzakh.</summary>
    [Fact]
    public void Within_finds_exactly_the_systems_a_capital_can_jump_into()
    {
        var targets = Map.Systems.Where(system => !Map[system.Region].Hidden && system.Security.Class != SecurityClass.High && Map[system.Region].Name.English != "Pochven" && system.Id != RouteFinder.Zarzakh).ToList();
        foreach (var from in Map.Systems.Where((_, index) => index % 100 == 0))
        {
            Assert.Equal(targets.Where(system => system != from && from.Position.LightYearsTo(system.Position) <= 7).Select(system => system.Id).ToHashSet(), Planner.Within(from.Id, 7).Select(system => system.System).ToHashSet());
        }

        Assert.Empty(Planner.Within(new SystemId(31000001), 10));
    }

    [Fact]
    public void Ends_at_a_stop_that_cannot_be_jumped_into()
    {
        var route = Planner.Plan(Id("Tama"), [Id("Amamake"), Id("Jita"), Id("HED-GP")], JumpDrive.Of(JumpClass.Capital, 5), Nothing);
        Assert.Equal((Id("Jita"), Id("Amamake")), (route.Unreachable!.Value, route.Steps[^1].System));
        Assert.Empty(Planner.Plan(new SystemId(31000001), [Id("Tama")], JumpDrive.Of(JumpClass.Capital, 5), Nothing).Steps);

        // Jumping out of high security is allowed.
        Assert.Null(Planner.Plan(Id("Jita"), [Id("Amamake")], JumpDrive.Of(JumpClass.Industrial, 5), Nothing).Unreachable);
    }

    [Fact]
    public void Other_systems_between_two_jumps_are_in_reach_of_both()
    {
        var (before, after) = (Id("Tama"), Id("Amamake"));
        var route = Planner.Plan(before, [after], JumpDrive.Of(JumpClass.Industrial, 5), Nothing);
        var mid = Assert.Single(route.Steps, step => step.System != before && step.System != after).System;
        var others = Planner.Between(before, after, 10, new HashSet<SystemId> { mid });
        Assert.NotEmpty(others);
        Assert.DoesNotContain(others, other => other.System == mid || other.System == after || other.System == before || other.System == RouteFinder.Zarzakh);
        Assert.All(others, other => Assert.True(Planner.Distance(before, other.System) <= 10 && Planner.Distance(other.System, after) <= 10));
        Assert.Equal(others.OrderBy(other => other.LightYears), others);
    }

    /// <summary>The example from the EVE University wiki: a carrier that jumps 5 light years twice, as soon as it can.</summary>
    [Fact]
    public void Fatigue_grows_with_every_jump_up_to_five_hours()
    {
        var drive = JumpDrive.Of(JumpClass.Capital, 5);
        var first = default(JumpFatigue).Jump(5, drive);
        Assert.Equal(new JumpFatigue(TimeSpan.FromMinutes(6), TimeSpan.FromMinutes(60)), first);
        var second = first.After(first.Cooldown).Jump(5, drive);
        Assert.Equal(new JumpFatigue(TimeSpan.FromMinutes(6), TimeSpan.FromMinutes(300)), second);
        Assert.Equal(TimeSpan.FromMinutes(29.4), second.After(second.Cooldown).Jump(5, drive).Cooldown);
        Assert.Equal(TimeSpan.FromMinutes(30), new JumpFatigue(default, TimeSpan.FromMinutes(300)).Jump(5, drive).Cooldown);

        // Only a tenth of the distance counts for a jump freighter, and a quarter for black ops.
        Assert.Equal(new JumpFatigue(TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(20)), default(JumpFatigue).Jump(10, JumpDrive.Of(JumpClass.Industrial, 5)));
        Assert.Equal(TimeSpan.FromMinutes(3), default(JumpFatigue).Jump(8, JumpDrive.Of(JumpClass.BlackOps, 5)).Cooldown);
        Assert.Equal(default, second.After(TimeSpan.FromHours(6)));
    }

    /// <summary>The Rhea is the example from the EVE University wiki. The Jump Freighters skill has no effect on other ships.</summary>
    [Theory]
    [InlineData(JumpClass.Industrial, IndustrialShip.Rhea, 0, 0, 10_000)]
    [InlineData(JumpClass.Industrial, IndustrialShip.Rhea, 4, 4, 3600)]
    [InlineData(JumpClass.Industrial, IndustrialShip.Rhea, 5, 5, 2500)]
    [InlineData(JumpClass.Industrial, IndustrialShip.Anshar, 5, 5, 2350)]
    [InlineData(JumpClass.Industrial, IndustrialShip.Ark, 5, 5, 2200)]
    [InlineData(JumpClass.Industrial, IndustrialShip.Nomad, 5, 5, 2050)]
    [InlineData(JumpClass.Industrial, IndustrialShip.Rorqual, 5, 5, 2000)]
    [InlineData(JumpClass.Capital, IndustrialShip.Rhea, 5, 5, 1500)]
    [InlineData(JumpClass.Supercapital, IndustrialShip.Rhea, 4, 5, 1800)]
    [InlineData(JumpClass.BlackOps, IndustrialShip.Rhea, 5, 5, 350)]
    public void Fuel_depends_on_the_ship_and_the_skills(JumpClass ship, IndustrialShip industrial, int conservation, int freighters, double amount) =>
        Assert.Equal(amount, new JumpFuel(conservation, industrial, freighters).PerLightYear(ship)!.Value, 6);

    [Fact]
    public void Fuel_of_a_way_is_that_of_all_jumps_each_rounded_up()
    {
        var route = new JumpRoute([new(Id("Tama"), 0, false, default, default), new(Id("Amamake"), 5, false, default, default), new(Id("HED-GP"), 1.0001, true, default, default)]);
        Assert.Equal(7500 + 1501, new JumpFuel().For(route, JumpClass.Capital));
        Assert.Null(new JumpFuel().For(route, JumpClass.Ansiblex));
        Assert.Equal(0, new JumpFuel().For(JumpRoute.None, JumpClass.Capital));
    }

    [Fact]
    public void The_plan_waits_until_the_drive_is_ready()
    {
        var route = Planner.Plan(Id("Tama"), [Id("Amamake")], JumpDrive.Of(JumpClass.Supercapital, 5), Nothing);
        Assert.Equal((4, 0), (route.Jumps, route.Steps[1].Wait.Ticks)); // there is no wait before the first jump
        Assert.All(route.Steps.Zip(route.Steps.Skip(1)), pair => Assert.Equal(pair.First.Tired.Cooldown, pair.Second.Wait));
        Assert.Equal(route.Steps.Sum(step => step.Wait.Ticks), route.Waits.Ticks);

        // A pilot who already has jump fatigue waits before the first jump, and longer after it.
        var tired = Planner.Plan(Id("Tama"), [Id("Amamake")], JumpDrive.Of(JumpClass.Supercapital, 5), Nothing, new JumpFatigue(TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(100)));
        Assert.Equal(TimeSpan.FromMinutes(4), tired.Steps[1].Wait);
        Assert.Equal(TimeSpan.FromMinutes(9.6), tired.Steps[2].Wait);
    }
}
