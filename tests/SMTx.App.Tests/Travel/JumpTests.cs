using SMTx.App.Details;
using SMTx.App.Resources;
using SMTx.App.Tests.Live;
using SMTx.App.Tests.World;
using SMTx.App.Travel;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Travel;

public sealed class JumpTests
{
    private static readonly SystemId Jita = FakeNewEden.Jita, Tama = FakeNewEden.Tama, Delve = FakeNewEden.Claimed, Hed = new(30001161), Near = new(30000162);

    [Fact]
    public void The_range_follows_the_character_and_any_system_can_be_added()
    {
        using var session = new LiveSession();
        var (app, panel) = (session.App, session.App.Panel<JumpsViewModel>("jumps"));
        var marks = () => app.Maps.Map("map").Travel;
        Assert.Equal((0, null), (marks().Reach.Length, panel.ReachText));
        panel.ShowRange = true;
        Assert.Equal([Jita], marks().Origins);
        var before = marks().Reach;
        Assert.Contains(before, mark => mark is { System: var system, IsAll: true } && system == Near);
        Assert.DoesNotContain(before, mark => app.Maps.Data[mark.System].Security.Class == SecurityClass.High);

        panel.Skill = 0;
        Assert.True(marks().Reach.Length < before.Length);
        panel.Skill = 5;
        panel.Ship = panel.Ships.Single(ship => ship.Value == JumpClass.Industrial);
        Assert.True(marks().Reach.Length > before.Length);
        Assert.Equal("Range: 10.00 ly", panel.RangeText);

        app.Navigation.Select(Hed);
        app.Panel<DetailsViewModel>("details").Actions.ToggleReachCommand.Execute(null);
        Assert.Equal([Hed, Jita], marks().Origins);
        Assert.DoesNotContain(marks().Reach, mark => mark.IsAll && mark.System == Near);
        Assert.Equal((Strings.JumpHideFrom, "HED-GP"), (app.Panel<DetailsViewModel>("details").Actions.ReachText, Assert.Single(panel.Origins).Name));

        session.Local.Arrive("Tama");
        app.Time.Advance(1);
        Assert.Equal([Hed, Tama], marks().Origins);
        panel.Origins[0].Remove.Execute(null);
        panel.ShowRange = false;
        Assert.Empty(marks().Reach);
    }

    [Fact]
    public async Task A_way_is_planned_with_waits_and_other_systems_to_stop_in()
    {
        var app = new TestApp();
        var panel = app.Panel<JumpsViewModel>("jumps");
        foreach (var system in new[] { Hed, Delve })
        {
            app.Navigation.Select(system);
            panel.AddSelectedCommand.Execute(null);
        }

        app.Navigation.Select(Jita);
        Assert.False(panel.AddSelectedCommand.CanExecute(null)); // no ship can jump there
        Assert.StartsWith("Jumps: ", panel.Summary, StringComparison.Ordinal);
        Assert.Equal((Strings.JumpStart, 2), (panel.Steps[0].Text, panel.Stops.Count));
        Assert.Contains("wait ", panel.Steps[2].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("wait ", panel.Steps[1].Text, StringComparison.Ordinal);
        var waits = app.Travel.Jumps.Route.Waits;
        panel.Tired = 200;
        Assert.True(app.Travel.Jumps.Route.Waits > waits);

        var step = panel.Steps.First(step => step.HasOthers);
        int at = panel.Steps.ToList().IndexOf(step);
        string other = step.Others[0].Name.Split(" (")[0];
        step.Others[0].Use.Execute(null);
        Assert.Equal((other, $"{at}  {other}"), (panel.Stops[1].Name, panel.Steps[at].Name));
        Assert.False(panel.Steps[at].HasOthers);

        await panel.CopyCommand.ExecuteAsync(null);
        Assert.StartsWith("Capital Route\n=============\n<url=showinfo:5//30001161>HED-GP</url>\n<url=showinfo:5//", app.Services.Copied, StringComparison.Ordinal);
        Assert.Contains(" LY)", app.Services.Copied, StringComparison.Ordinal);
        app.Travel.Routes.Avoid(app.Travel.Jumps.Route.Steps[at + 1 < panel.Steps.Count - 1 ? at + 1 : at].System.Value, true);
        panel.ClearCommand.Execute(null);
        Assert.Equal((false, null, 0), (panel.HasStops, panel.Summary, panel.Steps.Count));
    }

    [Fact]
    public void Beacons_are_typed_shown_and_kept()
    {
        var app = new TestApp();
        var panel = app.Panel<JumpsViewModel>("jumps");
        panel.BeaconText = "tama\n1DQ1-A\nNowhere\n";
        Assert.Equal("Not a system: Nowhere", panel.BeaconProblem);
        Assert.Equal([new(Tama, GatewayKind.Cyno), new(Delve, GatewayKind.Cyno)], app.Maps.Map("map").Travel.Gateways);

        var next = new TestApp(app.Settings.Current);
        Assert.Equal(2, next.Maps.Map("map").Travel.Gateways.Length);
        Assert.Equal("Tama\n1DQ1-A", next.Panel<JumpsViewModel>("jumps").BeaconText);
        panel.BeaconText = "";
        Assert.Empty(app.Maps.Map("map").Travel.Gateways);
    }
}
