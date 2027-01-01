using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Events;
using SMTx.App.Intel;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.App.World;
using SMTx.Core.Maps;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

public sealed class KillTests
{
    private readonly FakeWeb _web = FakeNewEden.Make();

    [Fact]
    public void A_kill_gets_from_zKillboard_to_the_map_and_the_list_and_leaves_again()
    {
        var app = new TestApp(web: _web);
        var kills = app.Panel<KillsViewModel>("kills");
        kills.Appear(true);
        Assert.Equal(Strings.KillsNothingYet, kills.Empty);
        _web.Kill(app, 1000, FakeNewEden.Jita, minutesAgo: 2);
        _web.Kill(app, 1001, FakeNewEden.Jita, minutesAgo: 1, ship: 670);
        app.Time.Advance(10);

        Assert.Equal(new KillMark(FakeNewEden.Jita, 2), Assert.Single(app.Maps.Map("map").Live.Kills));
        Assert.Equal(["Jita · Capsule", "Jita · Rifter"], kills.Items.Select(NameOf));
        Assert.EndsWith("Capsule · 125 M ISK\nBy Example Attacker (Other Alliance). Attackers: 1\nExample Victim (Example Alliance) · zKillboard", kills.Items[0].Summary, StringComparison.Ordinal);
        kills.Items[1].OpenLink!.Execute(null);
        Assert.Equal("https://zkillboard.com/kill/1000/", app.Services.Opened?.ToString());
        kills.Items[0].Show.Execute(null);
        Assert.Equal(FakeNewEden.Jita, app.Navigation.Selected);

        app.Options<KillOptionsViewModel>("kills").ShowPods = false;
        Assert.Equal(["Jita · Rifter"], kills.Items.Select(NameOf));
        app.Time.Advance(31 * 60);
        Assert.Empty(app.Maps.Map("map").Live.Kills);
        Assert.Equal(Strings.KillsNothingYet, kills.Empty);
    }

    [Fact]
    public void The_list_is_about_the_region_on_the_map_or_the_surroundings_of_a_character()
    {
        using var session = new LiveSession(_web);
        var app = session.App;
        var kills = app.Panel<KillsViewModel>("kills");
        kills.Appear(true);
        _web.Kill(app, 1000, FakeNewEden.Perimeter);
        _web.Kill(app, 1001, FakeNewEden.Claimed, victim: 90000009);
        app.Time.Advance(10);
        Assert.Equal(2, kills.Items.Count); // the map shows all kills

        app.Maps.Map("map").Resize(new(800, 600));
        app.Maps.Map("map").ShowRegion(app.Maps.Data[FakeNewEden.Claimed].Region, animate: false);
        app.Time.Advance(1);
        Assert.StartsWith("1DQ1-A", Assert.Single(kills.Items).Place, StringComparison.Ordinal);

        var options = app.Options<KillOptionsViewModel>("kills");
        options.Scope = options.Scopes.Single(scope => scope.Value == KillScope.Jumps5);
        Assert.Equal(options.Scope.Name, app.Panel<CampsViewModel>("camps").Scope.Name);
        Assert.Equal(options.Scope.Name, kills.Scope.Name);
        Assert.StartsWith("Perimeter", Assert.Single(kills.Items).Place, StringComparison.Ordinal);
        Assert.Contains($"Jumps: 1 ({FakeLogs.Pilot})", kills.Items[0].Distance, StringComparison.Ordinal);
    }

    [Fact]
    public void Kills_near_a_character_are_between_the_reports()
    {
        using var session = new LiveSession(_web);
        var intel = session.App.Panel<IntelViewModel>("intel");
        session.Say("Perimeter +3");
        _web.Kill(session.App, 1000, FakeNewEden.Perimeter, minutesAgo: 0);
        _web.Kill(session.App, 1001, FakeNewEden.Claimed, minutesAgo: 0, victim: 90000009);
        session.App.Time.Advance(10);

        Assert.Equal([(true, "Perimeter"), (false, "Perimeter")], intel.Items.Select(item => (item.IsKill, item.Place!)));
        intel.Items[0].OpenLink!.Execute(null);
        Assert.Equal("https://zkillboard.com/kill/1000/", session.App.Services.Opened?.ToString());
        intel.ShowKills = false;
        Assert.False(Assert.Single(intel.Items).IsKill);
    }

    [Fact]
    public void Camps_and_gangs_are_marked_and_called_a_guess()
    {
        var app = new TestApp(web: _web);
        var camps = app.Panel<CampsViewModel>("camps");
        camps.Appear(true);
        Assert.Equal(Strings.KillsNothingYet, camps.Empty);
        _web.Kill(app, 999, FakeNewEden.Jita, minutesAgo: 10);
        app.Time.Advance(10);
        Assert.Equal((Strings.CampsNone, false), (camps.Empty, camps.HasItems));
        _web.Kill(app, 1000, FakeNewEden.Jita, minutesAgo: 9, pilots: 5, gate: FakeNewEden.Perimeter);
        _web.Kill(app, 1001, FakeNewEden.Perimeter, minutesAgo: 3, pilots: 5, victim: 90000009);
        app.Time.Advance(10);

        var live = app.Maps.Map("map").Live;
        Assert.Equal(new CampMark(FakeNewEden.Jita, FakeNewEden.Perimeter), Assert.Single(live.Camps));
        Assert.Equal([FakeNewEden.Jita, FakeNewEden.Perimeter], Assert.Single(live.Gangs).Path);
        Assert.Equal(["Possible camp: Jita, gate to Perimeter", "Possible gang, last in Perimeter"], camps.Items.Select(guess => guess.Lines[0][0].Text));
        Assert.Contains("Jita → Perimeter", camps.Items[1].Summary, StringComparison.Ordinal);
        Assert.Equal([EventKind.Camp, EventKind.Gang], camps.Items.Select(guess => guess.Kind));
        Assert.Null(camps.Empty);

        // The selected item stays selected when another arrives above it.
        camps.List.SelectedRow = camps.List.Rows[1];
        _web.Kill(app, 1002, FakeNewEden.Perimeter, minutesAgo: 0, pilots: 5, victim: 90000010, gate: FakeNewEden.Jita);
        app.Time.Advance(10);
        Assert.True(camps.Items.Count > 2);
        Assert.Equal(EventKind.Gang, Assert.IsType<EventItem>(camps.List.SelectedRow).Kind);

        // The filter by location is shared with the kills, but the mode is separate.
        camps.List.IsFeed = true;
        Assert.Equal((EventMode.Feed, EventMode.Compact), (app.Settings.Current.Feed.CampMode, app.Settings.Current.Feed.KillMode));
    }

    [Fact]
    public void Turned_off_nothing_is_read_and_the_map_uses_the_hourly_counts()
    {
        var app = new TestApp(new AppSettings { World = new WorldSettings(Kills: false) }, web: _web);
        var (map, kills) = (app.Panel<MapViewModel>("map"), app.Panel<KillsViewModel>("kills"));
        map.Appear(true);
        kills.Appear(true);
        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.Intel);
        app.Time.Advance(10);
        Assert.Equal(0, _web.Count("zkillboard"));
        Assert.Equal(Strings.KillsOff, kills.Empty);
        Assert.Equal("15", Assert.Single(map.Navigator.MapValues.Values).Text);

        app.Options<KillOptionsViewModel>("kills").IsOn = true;
        _web.Kill(app, 1000, FakeNewEden.Perimeter);
        app.Time.Advance(10);
        Assert.Equal((FakeNewEden.Perimeter, "1"), (map.Navigator.MapValues.Values.Single().System, map.Navigator.MapValues.Values.Single().Text));
    }

    [Fact]
    public void The_map_says_when_zKillboard_is_gone_and_uses_the_hourly_counts_once_it_is_off()
    {
        _web.Put("sequence.json", "{}", System.Net.HttpStatusCode.InternalServerError);
        var app = new TestApp(web: _web);
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.Intel);
        app.Time.Advance(30);
        Assert.Equal(Strings.ValueKillsMissing, map.Problem);

        app.Settings.Change(s => s with { World = new WorldSettings(Kills: false) });
        app.Time.Advance(5);
        Assert.Null(map.Problem);
        Assert.Equal("15", Assert.Single(map.Navigator.MapValues.Values).Text);
    }

    [Fact]
    public void Kills_are_back_after_they_were_off_for_a_moment()
    {
        var app = new TestApp(web: _web);
        _web.Kill(app, 999, FakeNewEden.Perimeter, minutesAgo: 9, victim: 90000009);
        _web.Kill(app, 1000, FakeNewEden.Jita);
        app.Time.Advance(10);
        Assert.Equal(2, app.World.Kills.Length);
        app.Settings.Change(s => s with { World = new WorldSettings(Kills: false) });
        Assert.Empty(app.World.Kills);
        app.Settings.Change(s => s with { World = new WorldSettings() });
        app.Time.Advance(10);
        Assert.Equal(2, app.World.Kills.Length);
    }

    [AvaloniaFact]
    public void The_list_says_what_the_active_character_thinks_of_the_victim()
    {
        var app = new TestApp(web: _web);
        var kills = app.Panel<KillsViewModel>("kills");
        kills.Appear(true);
        _web.Kill(app, 1000, FakeNewEden.Jita);
        app.Time.Advance(10);
        app.Situation.Take("Example", [new("Example", new(new(new(98000009), null), [new(99000001, -10)], [], []))], false);
        Assert.Equal(ValueColours.OfStanding(-2), kills.Items[0].Standing);
        Assert.Contains($"(Example Alliance) · Standings: {Strings.StandingTerrible}", kills.Items[0].Summary, StringComparison.Ordinal);

        // The whole row is lightly tinted in that colour. A row without a standing is not.
        _web.Kill(app, 1001, FakeNewEden.Perimeter, victim: 90000009, alliance: 99000002);
        app.Time.Advance(10);
        var window = new Window { Width = 600, Height = 400, Content = new KillsView { DataContext = kills } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var tints = window.GetVisualDescendants().OfType<ListBoxItem>().ToDictionary(row => ((EventItem)row.DataContext!).Id, row => ((ISolidColorBrush)row.Background!).Color);
        var red = ValueColours.OfStanding(-2);
        Assert.Equal((red.Red, red.Green, red.Blue), (tints[1000].R, tints[1000].G, tints[1000].B));
        Assert.InRange(tints[1000].A, 1, 80);
        Assert.Equal(0, tints[1001].A);
        window.Close();
    }

    [Fact]
    public void The_owners_of_the_region_are_listed_in_the_colours_of_the_map()
    {
        var app = new TestApp(web: _web);
        var panel = app.Panel<SovereigntyViewModel>("sovereignty");
        panel.Appear(true);
        app.Time.Advance(3);
        Assert.False(panel.Owners.HasAny);
        app.Maps.Map("map").Resize(new(800, 600));
        app.Maps.Map("map").ShowRegion(app.Maps.Data[FakeNewEden.Claimed].Region, animate: false);
        app.Situation.Take("Example", [new("Example", new(new(new(98000009), new(99000001)), [], [], []))], false);
        app.Time.Advance(3);

        Assert.Equal(("Who holds Delve", "Delve", 2), (panel.Owners.Title, panel.Owners.RegionName, panel.Owners.All.Count));
        var owner = panel.Owners.All.Single(row => row.Name == "[EXMPL] Example Alliance");
        Assert.Equal((ValueColours.OfOwner(99000001), "Systems: 1", Strings.StandingExcellent), (owner.Colour, owner.Systems, owner.Standing));
        owner.Open!.Execute(null);
        Assert.Equal("https://zkillboard.com/alliance/99000001/", app.Services.Opened?.ToString());

        // The maps can show this owner alone.
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        owner.Pick!.Execute(null);
        Assert.Equal((BackgroundKind.Owner, "Only Example Alliance"), (map.Background.Value, map.PickedOwner));
        Assert.Equal([FakeNewEden.Claimed], map.Navigator.MapValues.Background.Select(mark => mark.System));
        map.ShowAllOwnersCommand.Execute(null);
        Assert.Null(map.PickedOwner);
        Assert.True(map.Navigator.MapValues.Background.Length > 1);

        app.Maps.Map("map").ShowRegion(app.Maps.Data[FakeNewEden.Jita].Region, animate: false);
        app.Options<SovereigntyOptionsViewModel>("sovereignty").IsRegionOnly = true;
        Assert.Equal((0, Strings.FightsElsewhere), (panel.Timers.Items.Count, panel.Timers.Empty));
    }

    [Fact]
    public void The_last_hour_can_be_looked_at_again()
    {
        using var session = new LiveSession(_web);
        var (app, map) = (session.App, session.App.Maps.Map("map"));
        app.Settings.Change(s => s with { World = new WorldSettings(KillMinutes: 5) });
        session.Say("Perimeter +3");
        _web.Kill(app, 1000, FakeNewEden.Jita, minutesAgo: 0);
        app.Time.Advance(1500);
        session.Say("Perimeter clear");
        app.Time.Advance(900);
        Assert.Empty(map.Live.Kills);
        Assert.Empty(map.Live.Hostiles);

        app.Situation.LookBack(TimeSpan.FromMinutes(39));
        Assert.Equal((FakeNewEden.Perimeter, 3, false), (map.Live.Hostiles[0].System, map.Live.Hostiles[0].Count, map.Live.Hostiles[0].IsClear));
        Assert.Equal(new KillMark(FakeNewEden.Jita, 1), Assert.Single(map.Live.Kills));
        app.Situation.LookBack(TimeSpan.FromMinutes(14.5));
        Assert.True(Assert.Single(map.Live.Hostiles).IsClear);

        app.Situation.Play();
        app.Time.Advance(5);
        Assert.InRange((app.Time.GetUtcNow() - app.Situation.Moment).TotalMinutes, 8.5, 10.5);
        app.Time.Advance(15);
        Assert.Equal((null, false), (app.Situation.Past, app.Situation.IsPlaying));
        Assert.Empty(map.Live.Hostiles);

        // When left alone, the chosen moment does not go further back than an hour.
        app.Situation.LookBack(TimeSpan.FromMinutes(59));
        app.Time.Advance(180);
        Assert.Equal(60, (app.Time.GetUtcNow() - app.Situation.Moment).TotalMinutes, 1);
        app.Situation.LookBack(TimeSpan.Zero);
        Assert.Null(app.Situation.Past);
    }

    [Fact]
    public void Fights_over_sovereignty_are_listed_with_those_that_run_first()
    {
        var app = new TestApp(web: _web);
        var panel = app.Panel<SovereigntyViewModel>("sovereignty");
        Assert.Equal(0, _web.Count("campaigns"));
        panel.Appear(true);
        app.Time.Advance(3);
        Assert.Equal(2, panel.Timers.Items.Count);
        Assert.Equal(("Running. The defender has 60%\nCommand nodes still needed: about 9 for the attackers, 6 for the defender", "Defender: Example Alliance", 0.6), (panel.Timers.Items[0].Score, panel.Timers.Items[0].Defender, panel.Timers.Items[0].Progress));
        Assert.Equal(("1 d 1 h", "EVE 19:30"), (panel.Timers.Items[1].Countdown, panel.Timers.Items[1].Time));
        Assert.Contains("Starts in 1 d 1 h, at 19:30 (EVE time)", panel.Timers.Items[1].Summary, StringComparison.Ordinal);

        _web.Put("/sovereignty/campaigns", "[]");
        app.Time.Advance(31);
        Assert.Equal((0, Strings.NoCampaigns), (panel.Timers.Items.Count, panel.Timers.Empty));
    }

    [Fact]
    public void Conflicts_lists_what_the_factions_do()
    {
        var app = new TestApp(web: _web);
        var panel = app.Panel<ConflictsViewModel>("conflicts");
        panel.Appear(true);
        app.Time.Advance(1);
        var incursion = Assert.Single(panel.Incursions.Items);
        Assert.Equal(("Kimotoro", "The Forge", true), (incursion.Name, incursion.Region, incursion.HasBoss));
        Assert.Contains("Tama", Assert.Single(panel.Insurgencies.Items).Origin, StringComparison.Ordinal);
        Assert.Contains("Systems: 1, on the frontline: 0, taken from the enemy: 1", Assert.Single(panel.War.Militias).Summary, StringComparison.Ordinal);
        Assert.Equal(0.45, Assert.Single(panel.War.Contested).Progress);
        Assert.Equal((null, null, null), (panel.Incursions.None, panel.Insurgencies.None, panel.War.None));
    }

    [Fact]
    public void The_list_has_modes_of_its_own_and_keeps_rows_that_are_the_same()
    {
        var app = new TestApp(web: _web);
        var kills = app.Panel<KillsViewModel>("kills");
        kills.Appear(true);
        _web.Kill(app, 1000, FakeNewEden.Jita, minutesAgo: 9, pilots: 5, gate: FakeNewEden.Perimeter);
        _web.Kill(app, 1001, FakeNewEden.Perimeter, minutesAgo: 3, pilots: 5, victim: 90000009, ship: 670);
        app.Time.Advance(10);
        var jita = kills.Items.Single(item => item.Place == "Jita");

        _web.Kill(app, 1002, FakeNewEden.Jita, minutesAgo: 0);
        app.Time.Advance(10);
        Assert.Equal(3, kills.Items.Count);
        Assert.Same(jita, kills.Items[^1]);

        kills.List.IsGrouped = true;
        Assert.Equal([("Jita", 2), ("Perimeter", 1)], kills.List.Rows.Cast<EventGroup>().Select(group => (group.Name, group.Count)));
        Assert.Equal((EventMode.Grouped, EventMode.Compact), (app.Settings.Current.Feed.KillMode, app.Settings.Current.Feed.Mode));

        kills.List.IsFeed = true;
        kills.ShowPods = false;
        Assert.Equal(["Jita", "Jita"], kills.List.Rows.Cast<EventItem>().Select(item => item.Place));
        Assert.False(app.Options<KillOptionsViewModel>("kills").ShowPods);

        SystemId? shown = null;
        app.Navigation.SystemRequested += system => shown = system;
        kills.List.SelectedRow = kills.List.Rows[0];
        Assert.Equal((FakeNewEden.Jita, null), (app.Navigation.Selected, shown));
        kills.List.Rows[0].Show.Execute(null);
        Assert.Equal(FakeNewEden.Jita, shown);
    }

    [AvaloniaTheory]
    [InlineData(EventMode.Compact)]
    [InlineData(EventMode.Feed)]
    public void Losses_have_the_icons_of_the_overview_and_are_not_written_out(EventMode mode)
    {
        var app = new TestApp(web: _web);
        var kills = app.Panel<KillsViewModel>("kills");
        kills.Appear(true);
        kills.List.Mode = mode;
        _web.Kill(app, 1000, FakeNewEden.Jita, minutesAgo: 2);
        _web.Kill(app, 1001, FakeNewEden.Perimeter, minutesAgo: 1, victim: 90000009, ship: 670);
        app.Time.Advance(10);
        var window = new Window { Width = 1000, Height = 400, Content = new KillsView { DataContext = kills } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var list = window.FindDescendantOfType<ListBox>()!;
        var pictures = list.GetVisualDescendants().OfType<PathIcon>().Where(icon => icon.Classes.Contains("event")).Select(icon => icon.FindDescendantOfType<Image>()?.Source).ToList();
        Assert.Equal(2, pictures.Count);
        Assert.DoesNotContain(null, pictures);
        Assert.NotSame(pictures[0], pictures[1]);
        Assert.DoesNotContain(list.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && (text.Text == Strings.ShipKill || text.Text == Strings.PodKill));
        Assert.Contains(Strings.PodKill, kills.Items[0].Summary, StringComparison.Ordinal);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(587, "Rifter", "frigate")]
    [InlineData(32880, "Venture", "miningfrigate")]
    [InlineData(35832, "Astrahus", "citadelmedium")]
    [InlineData(2233, "Customs Office", "customsoffice")]
    [InlineData(23055, "Templar I", "fightersquad")]
    [InlineData(1, null, null)]
    public void What_was_lost_has_its_name_and_its_icon_of_the_overview(int type, string? name, string? icon)
    {
        var app = new TestApp(web: _web);
        var kills = app.Panel<KillsViewModel>("kills");
        kills.Appear(true);
        _web.Kill(app, 1000, FakeNewEden.Jita, ship: type);
        app.Time.Advance(10);

        var item = Assert.Single(kills.Items);
        Assert.Equal((name ?? Strings.UnknownShip, icon), (item.Brief[0][0].Text, item.Overview));

        var shown = new PathIcon { Classes = { "event" } };
        EventLook.SetKind(shown, item.Kind);
        OverviewIcons.SetName(shown, item.Overview);
        var window = new Window { Content = shown, RequestedThemeVariant = ThemeVariant.Dark };
        window.Show();
        var dark = shown.FindDescendantOfType<Image>()!.Source;
        window.RequestedThemeVariant = ThemeVariant.Light;
        Dispatcher.UIThread.RunJobs();
        var light = shown.FindDescendantOfType<Image>()!.Source;
        window.Close();
        Assert.NotNull(dark); // a wreck icon if the app does not know the ship
        Assert.NotNull(light);
        Assert.NotSame(dark, light);
        Assert.Equal(icon is null ? null : OverviewIcons.Find(icon, isLight: true), OverviewIcons.GetPicture(shown));
    }

    [AvaloniaFact]
    public void The_ticker_of_the_alliance_that_lost_the_ship_has_a_column()
    {
        var app = new TestApp(web: _web);
        var kills = app.Panel<KillsViewModel>("kills");
        kills.Appear(true);
        _web.Kill(app, 1000, FakeNewEden.Jita, minutesAgo: 2);
        _web.Kill(app, 1001, FakeNewEden.Jita, minutesAgo: 1, alliance: 0);
        app.Time.Advance(15);
        Assert.Equal([null, "EXMPL"], kills.Items.Select(item => item.Ticker));

        var window = new Window { Width = 600, Height = 400, Content = new KillsView { DataContext = kills } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "EXMPL");
        window.Width = 330;
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "EXMPL");
        window.Close();
    }

    [AvaloniaFact]
    public void Everything_that_can_be_lost_has_an_icon()
    {
        var data = ShippedMap.LoadShips();
        Assert.All(data.Ships.Concat(data.Others), type => Assert.True(type.Icon is { } icon && OverviewIcons.Find(icon, isLight: false) is not null, $"{type.Name.English} has no icon. Add its group to data/authored/overview-icons-of-groups.csv."));
        Assert.Equal(data.Ships.Concat(data.Others).Select(type => type.Icon!).ToHashSet(), Directory.EnumerateFiles(Path.Combine(ProjectFile.FindRoot(), "src", "SMTx.App", "Assets", "Overview")).Select(file => Path.GetFileNameWithoutExtension(file)!).ToHashSet());
    }

    private static string NameOf(EventItem item) => $"{item.Place} · {item.Brief[0][0].Text}";
}
