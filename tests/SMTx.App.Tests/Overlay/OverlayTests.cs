using SMTx.App.Overlay;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.App.Tests.World;
using SMTx.App.Travel;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Overlay;

public sealed class OverlayTests
{
    private static readonly SystemId Jita = FakeNewEden.Jita, Perimeter = FakeNewEden.Perimeter, Tama = FakeNewEden.Tama, Amarr = new(30002187), Dodixie = new(30002659);

    [Fact]
    public void It_follows_the_active_character_and_makes_a_new_map_only_for_another_region()
    {
        using var session = new LiveSession();
        var model = Open(session);
        Assert.Equal((FakeLogs.Pilot, "Jita", null), (model.Name, model.Place, model.Message));
        var map = model.Navigator!;
        Assert.NotNull(map.Scene.Data.Find(Perimeter));
        Assert.Null(map.Scene.Data.Find(Amarr));
        Assert.Equal(Jita, map.Live.Characters.Single(mark => mark.IsActive).System);

        session.Local.Arrive("Perimeter");
        session.App.Time.Advance(1);
        Assert.Same(map, model.Navigator);
        Assert.Equal(Perimeter, map.Live.Characters.Single(mark => mark.IsActive).System);

        session.App.Live.Activate(FakeLogs.Other);
        Assert.Equal((FakeLogs.Other, "Amarr"), (model.Name, model.Place));
        Assert.NotNull(model.Navigator!.Scene.Data.Find(Amarr));
    }

    [Fact]
    public void One_of_a_character_stays_with_that_character()
    {
        using var session = new LiveSession();
        var model = Open(session, FakeLogs.Other);
        Assert.Equal((FakeLogs.Other, "Amarr"), (model.Name, model.Place));

        // The overlay's own character is the active one there, whoever is active on the main map.
        Assert.Equal(Amarr, model.Navigator!.Live.Characters.Single(mark => mark.IsActive).System);
        model.Aim(Dodixie);
        session.App.Navigation.Select(Jita); // the menu still applies to the system it was opened for
        model.SetDestinationCommand.Execute(null);
        Assert.Empty(session.App.Travel.Routes.Stops);
        Assert.Equal((Amarr, Dodixie), (session.App.Travel.RouteOf(FakeLogs.Other).Steps[0].System, session.App.Travel.RouteOf(FakeLogs.Other).Steps[^1].System));
        Assert.Equal(session.App.Travel.RouteOf(FakeLogs.Other).Jumps, model.Dots.Length);
        model.ClearRouteCommand.Execute(null);
        Assert.Empty(model.Dots);
    }

    [Fact]
    public void An_unknown_place_is_said_and_the_map_comes_back()
    {
        using var session = new LiveSession();
        var model = Open(session);
        session.Local.Arrive("J123456");
        session.App.Time.Advance(1);
        Assert.Equal((null, Strings.OverlayNoPlace, "J123456"), (model.Navigator, model.Message, model.Place));

        // Back in the same system as before. SMT shows nothing in this case.
        session.Local.Arrive("Jita");
        session.App.Time.Advance(1);
        Assert.Equal((true, null), (model.Navigator is not null, model.Message));
    }

    [Fact]
    public void Without_anybody_it_waits()
    {
        var app = new TestApp(platform: new Platform(Overlays: new FakeOverlayPlatform()));
        app.Overlays!.Show(OverlayService.Active);
        var model = app.OverlayHost.Only.Model;
        Assert.Equal((Strings.OverlayNobody, Strings.OverlayWaits, ""), (model.Name, model.Message, model.Place));
        Assert.NotNull(model.Warning); // there are no logs either
        Assert.False(model.SetDestinationCommand.CanExecute(null));
    }

    [Fact]
    public void The_modes_show_the_region_or_what_is_near()
    {
        using var session = new LiveSession(FakeNewEden.Make());
        var model = Open(session);
        session.App.Time.Advance(2); // the overlay itself requests the kills
        Assert.Contains(model.Navigator!.MapValues.Values, value => value.System == Jita);
        Assert.All(model.Navigator.MapValues.Values, value => Assert.NotNull(model.Navigator.Scene.Data.Find(value.System)));
        Assert.Equal((OverlayMode.Hunter, Strings.OverlayHunter, ValueKind.Ratting), (model.Mode, model.ModeText, model.Navigator!.MapValues.Kind));

        model.SwitchModeCommand.Execute(null);
        Assert.Equal((OverlayMode.Gatherer, ValueKind.Distance), (model.Mode, model.Navigator.MapValues.Kind));
        var near = new JumpMap(session.App.Maps.Data).Within(Jita, OverlaySettings.DefaultJumps);
        Assert.Equal(near.Count, model.Navigator.Scene.Systems.Length);
        Assert.Equal("1", model.Navigator.MapValues.Values.Single(value => value.System == Perimeter).Text);

        // Each window has its own mode, which is kept after a restart.
        session.App.Overlays!.Show(FakeLogs.Other);
        Assert.Equal(OverlayMode.Hunter, session.App.OverlayHost.Windows[^1].Model.Mode);
        Assert.Equal(OverlayMode.Gatherer, session.App.Settings.Current.Overlay.Window(OverlayService.Active).Mode);
    }

    [Fact]
    public void Hunters_can_have_only_what_is_near_too()
    {
        using var session = new LiveSession(new AppSettings { Overlay = new OverlaySettings(Jumps: 2, WholeRegion: false, NpcKills: false, NpcChange: false) });
        var model = Open(session);
        Assert.Equal(new JumpMap(session.App.Maps.Data).Within(Jita, 2).Keys.ToHashSet(), model.Navigator!.Scene.Systems.Select(system => system.Id).ToHashSet());
        Assert.Equal(ValueKind.Security, model.Navigator.MapValues.Kind);
        Assert.Contains(model.Navigator.Scene.Systems, system => system.Constellation.Value != 0);
    }

    [Fact]
    public void Intel_shows_on_it_and_no_logs_are_a_warning()
    {
        using var session = new LiveSession(FakeNewEden.Make());
        var model = Open(session);
        session.App.Time.Advance(2);
        Assert.Null(model.Warning);
        session.Say("Perimeter +5");
        Assert.Contains(model.Navigator!.Live.Hostiles, mark => mark.System == Perimeter);

        session.App.Settings.Change(s => s with { Logs = s.Logs! with { Folder = Path.Combine(session.Logs.Folder, "gone") } });
        session.App.Time.Advance(2);
        Assert.NotNull(model.Warning);
    }

    [Fact]
    public void The_strip_shows_the_way_and_the_first_danger_on_it()
    {
        using var session = new LiveSession();
        var (routes, model) = (session.App.Travel.Routes, Open(session));
        Assert.Equal((0, null), (model.Dots.Length, model.RouteLine));
        routes.SetDestination(Dodixie);
        int jumps = routes.Route.Jumps;
        Assert.Equal((jumps, true), (model.Dots.Length, model.Dots[^1].IsStop));
        Assert.Equal($"Jumps: {jumps} · {Strings.OverlayNoDanger}", model.RouteLine);

        session.Say("Tama +15");
        int danger = routes.Route.Steps.ToList().FindIndex(step => step.System == Tama);
        Assert.Equal($"Jumps: {jumps} · danger in jump {danger}, Tama: {Strings.DangerHostiles}", model.RouteLine);
        Assert.Equal(DangerLevel.High, model.Dots[danger - 1].Level);
        Assert.Contains("Tama", model.Dots[danger - 1].Hint, StringComparison.Ordinal);

        session.App.Settings.Change(s => s with { Overlay = s.Overlay! with { Strip = false } });
        Assert.Equal((0, null), (model.Dots.Length, model.RouteLine));
    }

    [Fact]
    public void A_route_that_starts_elsewhere_says_so()
    {
        using var session = new LiveSession();
        var (routes, model) = (session.App.Travel.Routes, Open(session));
        routes.SetDestination(Dodixie);
        Assert.StartsWith("Jumps", model.RouteLine, StringComparison.Ordinal);
        routes.StartAt(Amarr);
        Assert.StartsWith(Strings.Format(Strings.RouteFrom, "Amarr"), model.RouteLine, StringComparison.Ordinal);
    }

    [Fact]
    public void Pointing_at_a_system_says_what_is_known_about_it()
    {
        using var session = new LiveSession(FakeNewEden.Make());
        var model = Open(session);
        session.App.Time.Advance(2);
        session.App.Travel.Routes.SetDestination(Dodixie);
        session.Say("Perimeter +5 example text");
        string? hint = model.HintOf(model.Navigator!.Scene.IndexOf(Perimeter));
        Assert.StartsWith("Perimeter · ", hint, StringComparison.Ordinal);
        Assert.Contains("NPCs killed", hint, StringComparison.Ordinal);
        Assert.Contains(Strings.DangerHostiles, hint, StringComparison.Ordinal);
        Assert.Contains("Example Scout: Perimeter +5 example text", hint, StringComparison.Ordinal);
        Assert.Equal((null, null), (model.HintOf(-1), model.HintOf(100000)));
    }

    [Fact]
    public void Bridges_to_other_regions_are_there_as_soon_as_they_are_known()
    {
        using var session = new LiveSession();
        var model = Open(session);
        Assert.Null(model.Navigator!.Scene.Data.Find(Amarr));
        session.App.Settings.Change(s => s with { Travel = new TravelSettings(Network: [new SavedBridge(Perimeter.Value, Amarr.Value)]) });
        Assert.NotNull(model.Navigator.Scene.Data.Find(Amarr));
        Assert.Contains("Amarr", model.HintOf(model.Navigator.Scene.IndexOf(Perimeter)), StringComparison.Ordinal);
        model.SwitchModeCommand.Execute(null);
        Assert.Null(model.Navigator.Scene.Data.Find(Amarr));
    }

    [Fact]
    public void Rows_fit_a_window_that_got_its_shape_before()
    {
        using var session = new LiveSession();
        var model = Open(session);
        model.Resize(new(900, 300));
        model.SwitchModeCommand.Execute(null);
        var places = model.Navigator!.Scene.Systems.Select(system => system.Schematic).ToList();
        Assert.True(places.Max(place => place.X) - places.Min(place => place.X) > 2 * (places.Max(place => place.Y) - places.Min(place => place.Y)));
    }

    [Theory]
    [InlineData(0, 300, 0, 0)]
    [InlineData(5, 300, 5, 18)]
    [InlineData(30, 300, 30, 10)]
    [InlineData(100, 300, 33, 8)] // 100 do not fit, so space is left to say how many more there are
    [InlineData(5, 3, 0, 0)]
    public void Dots_get_closer_and_then_are_counted(int dots, double width, int shown, double step) => Assert.Equal((shown, step), RouteStrip.Arrange(dots, width, 30));

    [Fact]
    public void Clicks_go_through_every_overlay_and_the_keys_bring_them_back()
    {
        using var session = new LiveSession();
        var overlays = session.App.Overlays!;
        Assert.False(session.Overlays.IsHeld);
        var model = Open(session);
        Assert.Equal((true, true, null), (session.Overlays.IsHeld, model.HasButtons, model.ThroughHint));

        session.Overlays.Press();
        Assert.Equal((true, true, false, Strings.OverlayBackByKeys), (overlays.IsClickThrough, session.App.OverlayHost.Only.IsThrough, model.HasButtons, model.ThroughHint));

        // An overlay opened in the meantime behaves like the others.
        overlays.Show(FakeLogs.Other);
        Assert.All(session.App.OverlayHost.Windows, window => Assert.Equal((true, false), (window.IsThrough, window.Model.HasButtons)));

        session.Overlays.Press();
        Assert.All(session.App.OverlayHost.Windows, window => Assert.Equal((false, true), (window.IsThrough, window.Model.HasButtons)));

        // Once no overlay is left, the hotkey is free for other programs again, and the next overlay takes clicks.
        overlays.SetClickThrough(true);
        overlays.Close(OverlayService.Active);
        overlays.Close(FakeLogs.Other);
        Assert.Equal((false, false), (session.Overlays.IsHeld, overlays.IsClickThrough));
    }

    [Fact]
    public void Without_the_keys_the_panel_and_the_menu_bring_them_back_and_say_so()
    {
        using var session = new LiveSession();
        session.Overlays.IsTaken = true;
        var model = Open(session);
        var panel = session.App.Panel<OverlaysViewModel>(OverlaysViewModel.PanelId);
        Assert.Equal((Strings.OverlayKeysTaken, Strings.OverlayKeysTaken), (panel.KeysText, session.App.Shell.Notice));

        panel.IsClickThrough = true;
        Assert.Equal((true, true, Strings.OverlayBackByPanel), (session.App.Shell.IsClickThrough, session.App.Shell.CanClickThrough, model.ThroughHint));
        session.App.Shell.ToggleClickThroughCommand.Execute(null);
        Assert.False(panel.IsClickThrough);

        // The other program has released the hotkey.
        session.Overlays.IsTaken = false;
        panel.IsClickThrough = true;
        Assert.Equal((Strings.OverlayKeys, Strings.OverlayBackByKeys), (panel.KeysText, model.ThroughHint));
    }

    [Fact]
    public void A_system_that_does_not_let_clicks_through_is_not_believed()
    {
        using var session = new LiveSession();
        var model = Open(session);
        session.App.OverlayHost.CanLetThrough = false;
        session.App.Overlays!.SetClickThrough(true);
        Assert.Equal((false, true, Strings.OverlayRefused), (session.App.Overlays.IsClickThrough, model.HasButtons, session.App.Shell.Notice));

        // The same applies to a window that is opened later.
        session.App.OverlayHost.CanLetThrough = true;
        session.App.Overlays.SetClickThrough(true);
        session.App.OverlayHost.CanLetThrough = false;
        session.App.Overlays.Show(FakeLogs.Other);
        Assert.False(session.App.Overlays.IsClickThrough);
        Assert.All(session.App.OverlayHost.Windows, window => Assert.Equal((false, true), (window.IsThrough, window.Model.HasButtons)));
    }

    [Fact]
    public void A_window_that_does_not_take_clicks_again_is_replaced()
    {
        using var session = new LiveSession();
        Open(session);
        session.App.Overlays!.SetClickThrough(true);
        session.App.OverlayHost.IsStuck = true;
        session.App.Overlays.SetClickThrough(false);
        Assert.Equal((2, false, false, true), (session.App.OverlayHost.Windows.Count, session.App.OverlayHost.Only.IsThrough, session.App.Overlays.IsClickThrough, session.App.OverlayHost.Only.Model.HasButtons));
    }

    [Fact]
    public void Systems_without_keys_or_click_through_say_so()
    {
        var platform = new FakeOverlayPlatform { Support = new(ClickThrough: false, Hotkey: false, StaysOnTop: false) };
        var app = new TestApp(platform: new Platform(Overlays: platform));
        app.Overlays!.Show(OverlayService.Active);
        app.Overlays.SetClickThrough(true);
        var panel = app.Panel<OverlaysViewModel>(OverlaysViewModel.PanelId);
        Assert.Equal((false, false, true, Strings.OverlayCannotThrough), (app.Overlays.IsClickThrough, app.OverlayHost.Only.Model.CanClickThrough, panel.MayNotStayOnTop, panel.KeysText));
        Assert.Null(new TestApp().Shell.Panels.Find(OverlaysViewModel.PanelId));
        Assert.Null(new TestApp().Shell.Options.Find(OverlayOptionsViewModel.PanelId));
        Assert.False(new TestApp().Shell.HasOverlays);
    }

    [Fact]
    public void What_was_open_opens_again_but_not_what_the_player_closed()
    {
        using var session = new LiveSession();
        var overlays = session.App.Overlays!;
        var model = Open(session);
        overlays.Show(FakeLogs.Other);
        overlays.Close(FakeLogs.Other);
        model.Remember(new(10, 20), new(300.4, 200));
        overlays.SetClickThrough(true);
        overlays.Dispose();
        Assert.All(session.App.OverlayHost.Windows, window => Assert.True(window.IsClosed));

        var saved = session.App.Settings.Current;
        Assert.Equal(new SavedOverlay(10, 20, 300, 200, OverlayMode.Hunter, IsOpen: true), saved.Overlay.Window(OverlayService.Active));
        var next = new TestApp(saved, new Platform(Overlays: new FakeOverlayPlatform()));
        next.Overlays!.Restore();
        Assert.Equal([OverlayService.Active], next.Overlays.OpenKeys);

        // Never click-through from the start: the player may not know yet how to turn it off.
        Assert.False(next.Overlays.IsClickThrough);
    }

    [Fact]
    public void The_panel_opens_and_closes_one_for_each_character()
    {
        using var session = new LiveSession();
        var panel = session.App.Panel<OverlaysViewModel>(OverlaysViewModel.PanelId);
        Assert.Equal([Strings.OverlayOfActive, FakeLogs.Pilot, FakeLogs.Other], panel.Items.Select(item => item.Name).OrderBy(name => name == Strings.OverlayOfActive ? 0 : name == FakeLogs.Pilot ? 1 : 2));
        Assert.All(panel.Items, item => Assert.Equal((false, Strings.OverlayOpen), (item.IsOpen, item.ActionText)));
        Assert.False(panel.HasOpen);

        panel.Items.Single(item => item.Name == FakeLogs.Other).Toggle.Execute(null);
        Assert.Equal(FakeLogs.Other, session.App.OverlayHost.Only.Model.Name);
        var open = panel.Items.Single(item => item.IsOpen);
        Assert.Equal((FakeLogs.Other, Strings.OverlayClose), (open.Name, open.ActionText));

        // It also counts when the player closes the window some other way.
        session.App.OverlayHost.Only.Close();
        Assert.All(panel.Items, item => Assert.False(item.IsOpen));
        session.App.Shell.ToggleOverlayCommand.Execute(null);
        Assert.True(session.App.Shell.IsOverlayOpen);
    }

    [Fact]
    public void The_look_is_kept_within_what_can_be_seen()
    {
        using var session = new LiveSession(new AppSettings { Overlay = new OverlaySettings(Background: -3, Strength: double.NaN, Jumps: 99) });
        var (panel, model) = (session.App.Options<OverlayOptionsViewModel>(OverlayOptionsViewModel.PanelId), Open(session));
        Assert.Equal((5, 100, 10), (panel.Background, panel.Strength, panel.Jumps));
        panel.Background = 50;
        panel.Strength = 1;
        panel.Jumps = null;
        Assert.Equal((128, OverlaySettings.Faintest), (model.BackgroundColour.Alpha, model.Strength));
        Assert.Equal((0.5, 10), (session.App.Settings.Current.Overlay.Background, session.App.Settings.Current.Overlay.Jumps));
    }

    private static OverlayViewModel Open(LiveSession session, string key = OverlayService.Active)
    {
        session.App.Overlays!.Show(key);
        return session.App.OverlayHost.Windows[^1].Model;
    }
}
