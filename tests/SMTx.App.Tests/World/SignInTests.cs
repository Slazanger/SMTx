using System.Net.Sockets;
using System.Text;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Characters;
using SMTx.App.Details;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Options;
using SMTx.App.Regions;
using SMTx.App.Resources;
using SMTx.App.Scans;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Organisations;
using SMTx.Core.Scans;
using SMTx.Eve.SignIn;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

public sealed class SignInTests
{
    private const string Pilot = FakeLogs.Pilot, Other = FakeLogs.Other;

    private readonly FakeWeb _web = FakeNewEden.Make();
    private readonly FakeTokenStore _store = new();

    [Fact]
    public void Characters_from_the_last_start_are_found_without_any_log()
    {
        var app = Start();
        app.Time.Advance(2);

        Assert.Equal([(Pilot, "Jita · client running", true, false), (Other, "Perimeter · client closed", true, false)], app.Characters.Select(item => (item.Name, item.Place, item.IsSignedIn, item.IsLost)));
        Assert.Equal(Pilot, app.Live.Active);
        Assert.Equal(2, app.Maps.Map("map").Live.Characters.Length);
        Assert.Contains(app.Shell.Sources.Items, item => item.Text == Strings.SourceSignIn);

        Place(FakeLogs.PilotId, FakeNewEden.Perimeter.Value);
        app.Time.Advance(6);
        Assert.Equal("Perimeter · client running", app.Characters[0].Place);
    }

    [Fact]
    public void A_wormhole_has_no_place_on_the_map_but_a_name()
    {
        _web.Put("/universe/names", """[{"id":31000005,"name":"Thera","category":"solar_system"}]""");
        Place(FakeLogs.PilotId, 31000005);
        var app = Start();
        Place(FakeLogs.PilotId, 31000005);
        app.Time.Advance(12);
        Assert.Equal((null, "Thera"), (app.Live.Characters[0].System, app.Live.Characters[0].Place));
        Assert.DoesNotContain(app.Maps.Map("map").Live.Characters, mark => mark.Name == Pilot);
    }

    [Fact]
    public void The_logs_are_faster_than_the_server()
    {
        var app = Start(logs: true, out var session);
        using (session)
        {
            app.Time.Advance(35);
            session!.Local.Arrive("Tama");
            app.Time.Advance(1);
            Assert.Equal(FakeNewEden.Tama, app.Live.Characters[0].System);
            app.Time.Advance(5); // the server still says Jita
            Assert.Equal(FakeNewEden.Tama, app.Live.Characters[0].System);
            Assert.Equal(2, app.Live.Characters.Length);
            Assert.All(app.Live.Characters, character => Assert.True(character.IsSignedIn));
        }
    }

    [Fact]
    public void Standings_follow_the_active_character_and_are_asked_for_only_when_shown()
    {
        _web.Put("/characters/affiliation", _ => FakeWeb.Answer(_web.Requests[^1].Body.Contains("90000001", StringComparison.Ordinal)
            ? """[{"character_id":90000001,"corporation_id":98000009,"alliance_id":99000001}]""" : """[{"character_id":90000002,"corporation_id":98000009,"alliance_id":99000002}]"""));
        var app = Start();
        app.Time.Advance(5);
        Assert.Equal(0, _web.Count("/affiliation"));
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        map.Ground = map.GroundChoices.Single(choice => choice.Value == GroundKind.Standings);
        app.Time.Advance(2);
        Assert.Null(map.Problem);
        Assert.Equal(FakeNewEden.Claimed, map.Navigator.Lens.Ground.MaxBy(mark => mark.Colour.Alpha).System);

        app.Live.Activate(Other);
        app.Time.Advance(2);
        Assert.Equal(FakeNewEden.Next, map.Navigator.Lens.Ground.MaxBy(mark => mark.Colour.Alpha).System);
    }

    [Fact]
    public void Panels_say_whose_standings_they_show_and_the_details_who_disagrees()
    {
        Affiliate();
        var app = Start(allowed: Scopes.Contacts);
        app.Navigation.Select(FakeNewEden.Next);
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        map.Ground = map.GroundChoices.Single(choice => choice.Value == GroundKind.Standings);
        var details = app.Panel<DetailsViewModel>("details");
        var regions = app.Panel<RegionsViewModel>("regions");
        details.Appear(true);
        regions.Appear(true);
        app.Time.Advance(4);

        Assert.All(new[] { map.Whose, regions.Whose }, whose => Assert.Equal($"Standings: {Pilot}", whose));
        map.Ground = map.GroundChoices[0];
        Assert.Null(map.Whose);
        map.Lens = map.LensChoices.Single(choice => choice.Value == LensKind.Standings);
        Assert.Equal($"Standings: {Pilot}", map.Whose);
        Assert.Equal($"{Pilot}: Terrible (−10)\n{Other}: Excellent (+10)", Standings());
        app.Maps.Map("map").Resize(new(800, 600));
        app.Maps.Map("map").ShowRegion(app.Maps.Data[FakeNewEden.Next].Region, animate: false);
        var owners = app.Panel<SovereigntyViewModel>("sovereignty");
        owners.Appear(true);
        Assert.Equal($"Standings: {Pilot}", owners.Whose);
        Assert.Contains(owners.Owners, owner => (owner.Standing, owner.Facts.Others) == ("Terrible", $"{Other}: Excellent"));
        app.Live.Activate(Other);
        Assert.Equal($"{Other}: Excellent (+10)\n{Pilot}: Terrible (−10)", Standings());
        Assert.All(new[] { map.Whose, regions.Whose }, whose => Assert.Equal($"Standings: {Other}", whose));

        // They agree about nobody they know.
        app.Situation.Take(Pilot, [.. app.Situation.Opinions.Where(opinion => opinion.Name == Pilot)], false);
        Assert.Equal(("Terrible (−10)", null), (Standings(), map.Whose));

        string Standings() => details.News.Single(fact => fact.Label == Strings.GroundStandings).Value;
    }

    [AvaloniaFact]
    public void A_signed_in_character_can_be_chosen_while_nobody_is_in_the_game()
    {
        Affiliate();
        var app = Start(characters: [new(FakeLogs.OtherId, Other, FakeSso.Client)], known: [("refresh-1", FakeLogs.OtherId, Other)], allowed: Scopes.Contacts);
        var regions = app.Panel<RegionsViewModel>("regions");
        regions.Appear(true);
        app.Time.Advance(4);
        var switcher = app.Shell.Switch;
        Assert.Equal((null, true, Strings.SwitchHint), (app.Live.Active, switcher.HasChoices, switcher.Hint));
        Assert.Equal(Strings.LensNeedsSignIn, regions.Problem);

        var view = new RegionsView { DataContext = regions };
        var window = new Window { Width = 1000, Height = 700, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var box = view.FindControl<ComboBox>("CharacterBox")!;
        Assert.True(box.IsEffectivelyEnabled);
        box.SelectedIndex = 0;
        app.Time.Advance(4);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((Other, Other), (app.Live.Active, (box.SelectedItem as CharacterChoice)?.Name));
        Assert.False(app.Live.ActiveCharacter!.IsOnline);
        Assert.NotNull(app.Situation.Standings);
        Assert.Null(regions.Problem);
        window.Close();
    }

    [Fact]
    public void Without_contacts_nobody_seems_to_be_neutral()
    {
        Affiliate();
        var app = Start(allowed: Scopes.Contacts);
        var known = new Standings(new(new(98000009), null), [new(99000002, -10)], [], []);
        var stranger = new Standings(new(new(98000008), null), [], [], []);
        app.Situation.Take(Pilot, [new(Pilot, known), new(Other, stranger, KnowsContacts: false)], true);
        Assert.Empty(app.Situation.Disagreeing(new(99000002), null));
        app.Situation.Take(Pilot, [new(Pilot, known), new(Other, stranger)], true);
        Assert.Equal([(Other, null)], app.Situation.Disagreeing(new(99000002), null));
        Assert.Empty(app.Situation.Disagreeing(new(99000001), null)); // neutral for both
    }

    [Fact]
    public void An_active_character_that_is_not_signed_in_borrows_no_standings()
    {
        Affiliate();
        var app = Start(logs: true, out var session, characters: [new(FakeLogs.OtherId, Other, FakeSso.Client)], known: [("refresh-1", FakeLogs.OtherId, Other)], allowed: Scopes.Contacts);
        using (session)
        {
            app.Live.Activate(Pilot);
            app.Navigation.Select(FakeNewEden.Next);
            var map = app.Panel<MapViewModel>("map");
            map.Appear(true);
            map.Ground = map.GroundChoices.Single(choice => choice.Value == GroundKind.Standings);
            var details = app.Panel<DetailsViewModel>("details");
            details.Appear(true);
            app.Time.Advance(4);
            Assert.Equal(Pilot, app.Live.Active);
            Assert.Equal(($"{Pilot} is not signed in, so their standings are not known", null), (map.Problem, map.Whose));
            Assert.Empty(map.Navigator.Lens.Ground);
            Assert.Equal($"{Other}: Excellent (+10)", details.News.Single(fact => fact.Label == Strings.GroundStandings).Value);
        }
    }

    [Fact]
    public void A_local_list_is_judged_by_the_own_character_on_it()
    {
        Affiliate();
        _web.Put("/universe/ids", """{"characters":[{"id":90000011,"name":"Example Friend"}]}""");
        var app = Start(allowed: Scopes.Contacts);
        var panel = app.Panel<PilotsViewModel>("local");
        panel.Appear(true);
        app.Time.Advance(4);
        var friend = new Pilot(new(90000011), "Example Friend", new(new(98000001), new(99000002)));

        Paste("Example Friend");
        Assert.Equal((Pilot, StandingLevel.Terrible), (app.Scans.Judge, app.Scans.StandingOf(friend)));
        Paste($"Example Friend\r\n{Other}");
        Assert.Equal((Other, StandingLevel.Excellent, $"Standings: {Other}"), (app.Scans.Judge, app.Scans.StandingOf(friend), panel.Whose));
        Paste($"{Other}\r\n{Pilot}");
        Assert.Equal(Pilot, app.Scans.Judge); // the active one

        void Paste(string text)
        {
            app.Services.Clipboard = text;
            panel.PasteCommand.Execute(null);
            app.Time.Advance(1);
        }
    }

    /// <summary>The first character is in the alliance that holds one system and an enemy of the one that holds the next, where the second character is.</summary>
    private void Affiliate()
    {
        _web.Put("/characters/affiliation", _ => FakeWeb.Answer(_web.Requests[^1].Body.Contains("90000001", StringComparison.Ordinal)
            ? """[{"character_id":90000001,"corporation_id":98000009,"alliance_id":99000001}]""" : """[{"character_id":90000002,"corporation_id":98000009,"alliance_id":99000002}]"""));
        _web.Put("/characters/90000001/contacts", """[{"contact_id":99000002,"contact_type":"alliance","standing":-10}]""");
        _web.Put("/characters/90000002/contacts", "[]");
    }

    [Fact]
    public void The_boss_of_a_fleet_sees_its_members_on_the_map()
    {
        _web.Put("/universe/names", """[{"id":90000011,"name":"Example Wing","category":"character"},{"id":90000012,"name":"Example Scout","category":"character"}]""");
        _web.Put("/characters/90000001/fleet", """{"fleet_boss_id":90000001,"fleet_id":77,"role":"squad_member","squad_id":1,"wing_id":1}""");
        string members = $$"""{"character_id":90000001,"solar_system_id":30000142,"ship_type_id":587},{"character_id":90000011,"solar_system_id":30000142,"ship_type_id":587},{"character_id":90000012,"solar_system_id":30002813,"ship_type_id":670}""";
        _web.Put("/fleets/77/members", $"[{members}]");
        var app = Start(allowed: "esi-fleets.read_fleet.v1");
        var panel = app.Panel<FleetViewModel>("fleet");
        panel.Appear(true);
        app.Time.Advance(12);

        Assert.Equal((false, "Members: 3, systems: 2"), (panel.NeedsSignIn, panel.News));
        Assert.Contains(panel.Items, row => row is { Title: "Example Wing", Side: "Rifter" });
        var map = app.Maps.Map("map");
        Assert.Equal([new(FakeNewEden.Jita, "Fleet (1)", "Example Wing"), new FleetMark(FakeNewEden.Tama, "Fleet (1)", "Example Scout")], map.Live.Fleet);
        Assert.Equal(0, _web.Count("/characters/90000002/fleet")); // not in the game

        app.Options<FleetOptionsViewModel>("fleet").Ships = true;
        Assert.Equal("Example Wing (Rifter)", map.Live.Fleet[0].Lines);
        app.Situation.LookBack(TimeSpan.FromMinutes(5));
        Assert.Empty(map.Live.Fleet);
        app.Situation.LookBack(TimeSpan.Zero);

        // Too many for their names.
        app.Options<FleetOptionsViewModel>("fleet").Names = 1;
        _web.Put("/fleets/77/members", $$"""[{{members}},{"character_id":90000013,"solar_system_id":30000142,"ship_type_id":587}]""");
        app.Time.Advance(12);
        Assert.Equal("Fleet (2)", map.Live.Fleet[0].Lines);

        // Somebody else has the command now.
        _web.Put("/fleets/77/members", """{"error":"The fleet does not exist or you don't have access to it!"}""", System.Net.HttpStatusCode.NotFound);
        app.Time.Advance(12);
        Assert.Equal((Strings.FleetNotBoss, 0, 0), (panel.News, panel.Items.Count, map.Live.Fleet.Length));
        _web.Put("/characters/90000001/fleet", """{"error":"Character is not in a fleet"}""", System.Net.HttpStatusCode.NotFound);
        app.Time.Advance(130);
        Assert.Equal(Strings.FleetNone, panel.News);
    }

    [Fact]
    public void Members_of_a_fleet_go_away_when_EVE_does_not_answer()
    {
        _web.Put("/characters/90000001/fleet", """{"fleet_boss_id":90000001,"fleet_id":77}""");
        _web.Put("/fleets/77/members", """[{"character_id":90000011,"solar_system_id":30000142,"ship_type_id":587}]""");
        var app = Start(allowed: "esi-fleets.read_fleet.v1");
        app.Time.Advance(12);
        Assert.Single(app.Maps.Map("map").Live.Fleet);
        _web.Put("/fleets/77/members", "", System.Net.HttpStatusCode.BadGateway);
        app.Time.Advance(300);
        Assert.Empty(app.Maps.Map("map").Live.Fleet);
        Assert.Equal(Strings.FleetWaiting, app.Panel<FleetViewModel>("fleet").News);
    }

    [Fact]
    public void Fleets_are_not_asked_for_without_permission()
    {
        var app = Start();
        var panel = app.Panel<FleetViewModel>("fleet");
        panel.Appear(true);
        app.Time.Advance(100);
        Assert.Equal((true, Strings.FleetNeedsSignIn, 0), (panel.NeedsSignIn, panel.News, _web.Count("/fleet")));
    }

    private const string AllClones = "esi-clones.read_clones.v1\",\"esi-clones.read_implants.v1\",\"esi-universe.read_structures.v1";

    /// <summary>One clone in Jita with a name, one in a structure in Tama, and one in a structure that is closed to the character.</summary>
    private void Clone()
    {
        _web.Put("/characters/90000001/clones", """
            {"home_location":{"location_id":60003760,"location_type":"station"},"last_clone_jump_date":"2026-12-01T00:00:00Z","jump_clones":[
             {"jump_clone_id":1,"name":"Travel","location_id":60003760,"location_type":"station","implants":[]},
             {"jump_clone_id":2,"location_id":1000000000001,"location_type":"structure","implants":[9941,9899,2147483000]},
             {"jump_clone_id":3,"name":"","location_id":1000000000002,"location_type":"structure","implants":[]}]}
            """);
        _web.Put("/characters/90000001/implants", "[9941,9899]");
        _web.Put("/types/9899/icon?size=64", _ => new(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) });
        _web.Put("/universe/structures/1000000000001", """{"name":"Tama - Example Fortizar","owner_id":98000001,"solar_system_id":30002813}""");
        _web.Put("/universe/structures/1000000000002", """{"error":"Forbidden"}""", System.Net.HttpStatusCode.Forbidden);
    }

    [Fact]
    public void Clones_implants_and_the_home_station_are_shown_while_the_window_is_open()
    {
        const string Station = "Jita IV - Moon 4 - Caldari Navy Assembly Plant";
        Clone();
        var app = Start(allowed: AllClones);
        app.Time.Advance(130);
        Assert.Equal(0, _web.Count("/clones"));
        app.Navigation.ShowCharacters(Pilot);
        app.Time.Advance(2);

        var page = app.Shell.Characters.SelectedCharacter!;
        Assert.Equal((true, null), (page.HasClones, page.ClonesMissing));
        Assert.Equal(new CloneItem(Station, null, null, FakeNewEden.Jita), page.Home);
        Assert.Contains(page.Facts, fact => fact.Label == Strings.HomeStation && fact.Value == Station);
        Assert.Equal(["Slot 1: Ocular Filter - Basic", "Slot 2: Memory Augmentation - Basic"], page.ImplantsNow!.Items.Select(implant => implant.Text));
        Assert.Equal([1, 2, 3], page.ImplantsNow.Items[0].Picture);
        Assert.Null(page.ImplantsNow.Items[1].Picture); // the server has none
        Assert.Equal([Strings.StructureUnnamed, "Tama - Example Fortizar", "Travel"], page.JumpClones.Select(clone => clone.Title));
        Assert.Equal([null, FakeNewEden.Tama, FakeNewEden.Jita], page.JumpClones.Select(clone => clone.System));
        Assert.Equal((Station, true), (page.JumpClones[2].Place, page.JumpClones[2].Implants!.IsEmpty));
        Assert.EndsWith($"\n{Strings.UnknownName}", page.JumpClones[1].Implants!.Names, StringComparison.Ordinal); // newer than the app
        Assert.NotNull(page.LastCloneJump);
        page.ShowSystemCommand.Execute(FakeNewEden.Tama);
        Assert.Equal(FakeNewEden.Tama, app.Navigation.Selected);

        // The same list while nothing changed. Structures are not asked for each time, also not those that refuse.
        var (before, implants) = (page.JumpClones, page.ImplantsNow);
        app.Time.Advance(400);
        Assert.True(_web.Count("/characters/90000001/clones") >= 3);
        Assert.Equal(2, _web.Count("/universe/structures/"));
        Assert.True(before == page.JumpClones);
        Assert.Same(implants, page.ImplantsNow);

        app.Shell.Characters.Close();
        int asked = _web.Count("/clones");
        app.Time.Advance(400);
        Assert.Equal(asked, _web.Count("/clones"));
    }

    [Fact]
    public void Home_stations_and_clones_are_on_the_map_only_if_wanted()
    {
        Clone();
        var app = Start(allowed: AllClones);
        var map = app.Maps.Map("map");
        var options = app.Options<MapOptionsViewModel>("map").CharacterMarkers;
        app.Time.Advance(130);
        Assert.Equal((0, 0), (map.Live.Clones.Length, _web.Count("/clones")));
        Assert.DoesNotContain(app.Panel<MapViewModel>("map").Legend, item => item.Name == Strings.HomesOnMap);

        options[0].IsOn = true;
        app.Time.Advance(2);
        Assert.Equal([new CloneMark(FakeNewEden.Jita, true)], map.Live.Clones);
        Assert.Contains(app.Panel<MapViewModel>("map").Legend, item => item.Name == Strings.HomesOnMap);

        // The one in a structure that nobody may see is nowhere.
        options[1].IsOn = true;
        Assert.Equal([new CloneMark(FakeNewEden.Jita, true), new(FakeNewEden.Jita, false), new(FakeNewEden.Tama, false)], map.Live.Clones);
        app.Navigation.Select(FakeNewEden.Tama);
        var details = app.Panel<DetailsViewModel>("details");
        Assert.Equal([new(Strings.JumpClones, $"{Pilot} · Tama - Example Fortizar")], details.Own);
        app.Navigation.Select(FakeNewEden.Jita);
        Assert.Contains(details.News, fact => fact.Label == Strings.JumpClones && fact.Value.StartsWith($"{Pilot} · Travel · Jita IV", StringComparison.Ordinal));

        // Nothing is drawn again while nothing changed.
        var before = map.Live.Clones;
        app.Time.Advance(400);
        Assert.True(_web.Count("/characters/90000001/clones") >= 3);
        Assert.True(before == map.Live.Clones);

        options[0].IsOn = options[1].IsOn = false;
        Assert.Empty(map.Live.Clones);
        int asked = _web.Count("/clones");
        app.Time.Advance(400);
        Assert.Equal(asked, _web.Count("/clones"));
    }

    [Fact]
    public void Clones_say_why_they_are_missing()
    {
        Clone();
        var app = Start();
        app.Navigation.ShowCharacters(Pilot);
        app.Time.Advance(130);
        var page = app.Shell.Characters.SelectedCharacter!;
        Assert.Equal((false, true, Strings.ClonesNeedSignIn, 0), (page.HasClones, page.NeedsClonePermission, page.ClonesMissing, _web.Count("/clones")));
        Assert.Null(page.Home);
    }

    [Fact]
    public void Structures_with_clones_are_asked_for_only_with_permission_and_an_outage_is_said()
    {
        Clone();
        var app = Start(allowed: "esi-clones.read_clones.v1\",\"esi-clones.read_implants.v1");
        app.Navigation.ShowCharacters(Pilot);
        app.Time.Advance(4);
        var page = app.Shell.Characters.SelectedCharacter!;
        Assert.Equal(2, page.JumpClones.Count(clone => clone.Title == Strings.StructureUnnamed));
        Assert.Equal(0, _web.Count("/universe/structures/"));

        // The other one has no answer at all.
        app.Navigation.ShowCharacters(Other);
        app.Time.Advance(60);
        Assert.Equal(Strings.SignInNoAnswer, app.Shell.Characters.SelectedCharacter!.ClonesMissing);
    }

    [AvaloniaFact]
    public void The_page_shows_the_clones()
    {
        Clone();
        var app = Start(allowed: AllClones);
        app.Navigation.ShowCharacters(Pilot);
        app.Time.Advance(4);
        app.Shell.Characters.SelectedCharacter!.Tab = CharacterTab.Clones;
        var window = new CharacterWindow { DataContext = app.Shell.Characters };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var view = window.GetVisualDescendants().OfType<CharacterPageView>().Single();
        Assert.True(view.FindControl<ScrollViewer>("ClonesPage")!.IsEffectivelyVisible);
        Assert.Equal(3, view.FindControl<ItemsControl>("CloneList")!.GetRealizedContainers().Count());

        // One for the home station and two for clones: the third is somewhere unknown.
        var places = view.GetVisualDescendants().OfType<Button>().Where(button => button.Command == app.Shell.Characters.SelectedCharacter!.ShowSystemCommand && button.IsEffectivelyVisible).ToList();
        Assert.Equal([FakeNewEden.Jita, FakeNewEden.Tama, FakeNewEden.Jita], places.Select(button => button.CommandParameter));

        // The icons say their names, and the arrow shows them all, for whoever has no mouse.
        var part = view.FindControl<ContentControl>("ImplantPart")!;
        Assert.Equal(["Slot 1: Ocular Filter - Basic", "Slot 2: Memory Augmentation - Basic"], part.GetVisualDescendants().OfType<Border>().Select(ToolTip.GetTip).OfType<string>());
        var names = part.GetVisualDescendants().OfType<SelectableTextBlock>().Single();
        Assert.False(names.IsEffectivelyVisible);
        part.GetVisualDescendants().OfType<ToggleButton>().Single().IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(names.IsEffectivelyVisible);
        window.Close();
    }

    [Fact]
    public async Task Signing_out_forgets_everything()
    {
        var app = Start();
        app.Time.Advance(2);
        await app.SignIn.SignOutAsync(new(FakeLogs.PilotId));

        Assert.Equal([Other], app.Live.Characters.Select(character => character.Name));
        Assert.Equal([FakeLogs.OtherId], _store.Tokens.Keys.Select(id => id.Value));
        Assert.Equal([FakeLogs.OtherId], app.Settings.Current.SignIn!.Characters!.Select(saved => saved.Id));
        Assert.Contains("token=refresh-1&", Assert.Single(_web.Requests, request => request.Address.EndsWith("/revoke", StringComparison.Ordinal)).Body, StringComparison.Ordinal);
        Assert.StartsWith("Signed out here, but EVE could not be told", app.SignIn.Problem, StringComparison.Ordinal); // this one has no such page
        int asked = _web.Count("/characters/90000001/");
        app.Time.Advance(600);
        Assert.Equal(asked, _web.Count("/characters/90000001/"));
    }

    [Fact]
    public void A_sign_in_that_EVE_ended_is_said_and_asked_no_more()
    {
        var app = Start(known: [("refresh-2", FakeLogs.OtherId, Other)]);
        app.Time.Advance(2);
        var item = app.Characters[0];
        Assert.Equal((true, Strings.SignInAgain), (item.IsLost, item.SignInText));
        var source = app.Shell.Sources.Items.Single(source => source.Text.StartsWith(Strings.SourceSignIn, StringComparison.Ordinal));
        Assert.Contains($"{Pilot} has to sign in again", source.Hint, StringComparison.Ordinal);
        Assert.True(source.IsTrouble);
        Assert.Contains(Pilot, Assert.IsType<CharacterSourceItem>(source).Affected.Select(who => who.Name));
        int asked = _web.Count("/token");
        app.Time.Advance(1000);
        Assert.Equal(asked, _web.Count("/token"));
    }

    [Fact]
    public void A_store_that_is_locked_or_missing_is_said()
    {
        _store.IsLocked = true;
        var app = Start();
        app.Time.Advance(1);
        Assert.Equal("The saved sign-in cannot be read: Locked.", app.SignIn.Problem);
        Assert.True(app.SignIn.IsLost(new(FakeLogs.PilotId)));
    }

    [Fact]
    public void The_window_shows_the_corporation_and_what_was_allowed()
    {
        _web.Put("/characters/affiliation", """[{"character_id":90000001,"corporation_id":98000009,"alliance_id":99000001},{"character_id":90000002,"corporation_id":98000008}]""");
        _web.Put("/universe/names", """[{"id":98000009,"name":"Example Corporation","category":"corporation"},{"id":99000001,"name":"Example Alliance","category":"alliance"}]""");
        var app = Start(allowed: "esi-ui.write_waypoint.v1");
        app.Time.Advance(2);
        Assert.Equal(0, _web.Count("/characters/affiliation")); // nobody looks yet
        app.Navigation.ShowCharacters();
        app.Time.Advance(4);

        var page = Assert.IsType<CharacterItem>(app.Shell.Characters.Selected);
        Assert.Equal(Strings.UnknownName, Of(Strings.OrderCorporation)); // names are asked for once somebody wants them
        app.Time.Advance(2);
        Assert.Equal((Pilot, "Example Corporation", "Example Alliance", Strings.SignedIn), (page.Name, Of(Strings.OrderCorporation), Of(Strings.OrderAlliance), Of(Strings.CharacterSignIn)));
        Assert.Equal(
            [(Strings.PermissionPlace, Strings.PermissionGiven), (Strings.PermissionContacts, Strings.PermissionMissing), (Strings.SignInWaypoints, Strings.PermissionGiven), (Strings.SignInStructures, Strings.PermissionMissing), (Strings.SignInFleet, Strings.PermissionMissing), (Strings.SignInClones, Strings.PermissionMissing)],
            page.Permissions.Select(permission => (permission.About, permission.Status.Text)));
        Assert.Equal(Strings.ChangePermissions, page.SignInAction);
        page.ShowSignInCommand.Execute(null);
        Assert.Same(app.Shell.Characters.SignIn, app.Shell.Characters.Selected);

        string Of(string label) => page.Facts.Single(fact => fact.Label == label).Value;
    }

    [Fact]
    public void The_sign_in_and_the_client_have_states_of_their_own()
    {
        var app = Start(known: [("refresh-1", FakeLogs.PilotId, Pilot)]);
        app.Time.Advance(2);
        var window = app.Shell.Characters;
        app.Navigation.ShowCharacters(Pilot);
        var (pilot, other) = (window.Characters.Single(item => item.Name == Pilot), window.Characters.Single(item => item.Name == Other));
        Assert.Equal((SignInState.SignedIn, ClientState.Running), (pilot.SignIn, pilot.Client));
        Assert.Contains(pilot.Facts, fact => fact.Label == Strings.LastUpdate);

        // Nothing is known of the other one: EVE may not be asked, and there are no logs.
        Assert.Equal((SignInState.Expired, ClientState.Unknown, true, true), (other.SignIn, other.Client, other.NeedsAttention, other.CanSignInAgain));
        Assert.All(other.Permissions, permission => Assert.Equal(PermissionState.Unknown, permission.State));
        Assert.Equal((2, 0), (window.SignedIn.Count, window.Others.Count));
        window.Filter = window.Filters.Single(filter => filter.Value == CharacterFilter.Attention);
        Assert.Equal([Other], window.SignedIn.Items.Select(item => item.Name));

        // A sign-in that ends while the app runs. What was never allowed did not run out.
        Assert.Equal((PermissionState.Allowed, PermissionState.Missing), (pilot.Permissions[0].State, pilot.Permissions[^1].State));
        _eve!.Know();
        app.Time.Advance(1300);
        Assert.Equal((SignInState.Expired, PermissionState.Expired, PermissionState.Missing), (pilot.SignIn, pilot.Permissions[0].State, pilot.Permissions[^1].State));
    }

    [Fact]
    public async Task The_page_of_somebody_who_signed_out_goes_away()
    {
        var app = Start();
        app.Time.Advance(2);
        var window = app.Shell.Characters;
        app.Navigation.ShowCharacters(Other);
        await ((CharacterItem)window.Selected).SignOutCommand.ExecuteAsync(null);
        Assert.Equal((Pilot, 1), (window.SelectedId, window.Characters.Length));
        Assert.NotNull(window.SignIn.Problem); // the window still says that EVE was not told
    }

    [Fact]
    public async Task The_whole_way_through_the_browser()
    {
        var app = Start(known: [], characters: []);
        var panel = app.Shell.Characters.SignIn;
        Assert.Equal((false, true, true), (panel.CanSignIn, panel.NeedsClient, panel.AsksForClient));
        panel.Client = $" {FakeSso.Client} ";
        Assert.True(panel.CanSignIn);
        _eve!.Answer(_eve.Token(FakeLogs.PilotId, Pilot), "refresh-9");

        var signIn = app.SignIn.SignInAsync();
        Assert.True(panel.IsWaiting);
        string query = (await UntilAsync(() => app.Services.Opened)).Query;
        Assert.Contains("read_contacts", query, StringComparison.Ordinal);
        string state = query.Split("state=")[1].Split('&')[0];
        using (var browser = new TcpClient("127.0.0.1", TestApp.CallbackPort))
        {
            await browser.GetStream().WriteAsync(Encoding.ASCII.GetBytes($"GET /callback/?code=a&state={state} HTTP/1.1\r\n\r\n"), TestContext.Current.CancellationToken);
            await signIn.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        }

        Assert.Equal((false, null), (panel.IsWaiting, app.SignIn.Problem));
        Assert.Equal("refresh-9", _store.Tokens[new(FakeLogs.PilotId)]);
        Assert.Equal(new SavedSignIn(FakeLogs.PilotId, Pilot, FakeSso.Client), Assert.Single(app.Settings.Current.SignIn!.Characters!));
        app.Time.Advance(2);
        Assert.Equal("Jita · client running", Assert.Single(app.Characters).Place);
        string saved = System.Text.Json.JsonSerializer.Serialize(app.Settings.Current, SettingsJson.Default.AppSettings);
        Assert.DoesNotContain("refresh-9", saved, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_build_with_a_client_ID_asks_for_none_and_uses_its_own()
    {
        var settings = new AppSettings { SignIn = new SignInSettings("entered-client") };
        var app = new TestApp(settings, new Platform(EveClientId: FakeSso.Client), web: _web, tokens: _store);
        _ = new FakeSso(_web, new ManualTime());
        var panel = app.Shell.Characters.SignIn;
        Assert.Equal((true, false, false), (panel.CanSignIn, panel.NeedsClient, panel.AsksForClient));

        var signIn = app.SignIn.SignInAsync();
        Assert.Contains($"client_id={FakeSso.Client}&", (await UntilAsync(() => app.Services.Opened)).Query, StringComparison.Ordinal);
        app.SignIn.Cancel();
        await signIn.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_player_can_change_their_mind()
    {
        var app = Start(known: [], characters: []);
        app.Settings.Change(s => s with { SignIn = new SignInSettings(FakeSso.Client, Contacts: false, Structures: true, Clones: true) });
        var signIn = app.SignIn.SignInAsync();
        string query = (await UntilAsync(() => app.Services.Opened)).Query;
        Assert.DoesNotContain("contacts", query, StringComparison.Ordinal);
        Assert.Contains("esi-clones.read_clones.v1", query, StringComparison.Ordinal);
        Assert.Equal(2, query.Split("read_structures").Length); // once, though two choices want it
        app.SignIn.Cancel();
        await signIn.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        Assert.Equal((false, null, 0), (app.SignIn.IsWaiting, app.SignIn.Problem, app.Live.Characters.Length));
    }

    [Fact]
    public void The_player_registers_the_address_of_the_device()
    {
        var app = Start(known: [], characters: []);
        Assert.Contains("http://localhost:8763/callback/", app.Shell.Characters.SignIn.ClientHint, StringComparison.Ordinal);
        using var phone = new SignInService(app.Maps.Data, app.Live, app.World, app.Situation, app.Settings, app.Services, null, app.Time, run => run(), callback: new(SMTx.Eve.SignIn.AppCallback.UsualAddress));
        Assert.Equal("eveauth-smtx://callback/", phone.Callback);
    }

    private FakeSso? _eve;

    private static async Task<Uri> UntilAsync(Func<Uri?> look)
    {
        for (int i = 0; i < 1000; i++)
        {
            if (look() is { } found)
            {
                return found;
            }

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException();
    }

    private TestApp Start((string, long, string)[]? known = null, SavedSignIn[]? characters = null, string? allowed = null) => Start(false, out _, known, characters, allowed);

    /// <summary>Two characters are signed in: one online in Jita, the other offline in Perimeter.</summary>
    private TestApp Start(bool logs, out LiveSession? session, (string, long, string)[]? known = null, SavedSignIn[]? characters = null, string? allowed = null)
    {
        Presence(FakeLogs.PilotId, true);
        Presence(FakeLogs.OtherId, false);
        if (!_placed)
        {
            Place(FakeLogs.PilotId, FakeNewEden.Jita.Value);
        }

        Place(FakeLogs.OtherId, FakeNewEden.Perimeter.Value);
        characters ??= [new(FakeLogs.PilotId, Pilot, FakeSso.Client), new(FakeLogs.OtherId, Other, FakeSso.Client)];
        foreach (var (saved, i) in characters.Select((saved, i) => (saved, i)))
        {
            _store.Tokens[new(saved.Id)] = $"refresh-{i + 1}";
        }

        // The tokens are checked against the clock, which every fake starts at the same moment.
        _eve = new FakeSso(_web, new ManualTime());
        var settings = new AppSettings { SignIn = characters.Length > 0 ? new SignInSettings(FakeSso.Client, true, characters) : null };
        _eve.Allowed = allowed is null ? _eve.Allowed : $"""["{FakeSso.Location}","{FakeSso.Online}","{allowed}"]""";
        _eve.Know(known ?? [("refresh-1", FakeLogs.PilotId, Pilot), ("refresh-2", FakeLogs.OtherId, Other)]);
        session = logs ? new LiveSession(_web, settings, _store) : null;
        return session?.App ?? new TestApp(settings, web: _web, tokens: _store);
    }

    private bool _placed;

    private void Presence(long id, bool isOnline) => _web.Put($"/characters/{id}/online", $$"""{"online":{{(isOnline ? "true" : "false")}} }""");

    private void Place(long id, int system)
    {
        _placed |= id == FakeLogs.PilotId;
        _web.Put($"/characters/{id}/location", $$"""{"solar_system_id":{{system}} }""");
    }
}
