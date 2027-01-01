using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Overlay;
using SMTx.App.Resources;
using SMTx.App.Travel;
using SMTx.App.Tests.World;
using SMTx.Core.Routes;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Live;

public sealed class CharacterWindowTests
{
    [Fact]
    public void It_opens_at_the_active_character_then_where_it_was_and_at_whoever_is_asked_for()
    {
        using var session = new LiveSession();
        var (navigation, window) = (session.App.Navigation, session.App.Shell.Characters);
        int asked = 0;
        window.Requested += () => asked++;
        Assert.False(window.IsOpen);

        navigation.ShowCharacters();
        Assert.Equal((true, FakeLogs.Pilot, 2), (window.IsOpen, window.SelectedId, window.Characters.Length));
        navigation.ShowCharacters(FakeLogs.Other);
        Assert.Equal(FakeLogs.Other, window.SelectedId);
        window.Close();
        navigation.ShowCharacters();
        Assert.Equal((FakeLogs.Other, 3), (window.SelectedId, asked));
        navigation.ShowCharacters(CharacterWindowViewModel.SignInPage);
        Assert.Same(window.SignIn, window.Selected);
        navigation.ShowCharacters("Nobody Known");
        Assert.Same(window.SignIn, window.Selected);
        window.ShowEveryoneCommand.Execute(null);
        Assert.Equal((true, CharacterWindowViewModel.EveryonePage), (window.IsEveryone, window.SelectedId));
        window.ShowCommand.Execute(window.Characters[1]);
        Assert.Equal(FakeLogs.Other, window.SelectedId);
    }

    [Fact]
    public void Without_characters_it_opens_where_they_sign_in()
    {
        var app = new TestApp();
        app.Navigation.ShowCharacters();
        Assert.Same(app.Shell.Characters.SignIn, app.Shell.Characters.Selected);
    }

    [Fact]
    public void A_character_can_be_set_up_without_being_the_active_one()
    {
        using var session = new LiveSession();
        var (app, routes) = (session.App, session.App.Travel.Routes);
        app.Live.Pin(FakeLogs.Pilot);
        app.Navigation.ShowCharacters(FakeLogs.Other);
        var page = (CharacterItem)app.Shell.Characters.Selected;
        Assert.Equal((false, false, $"Default for all: {Strings.RouteShortest}", $"Default for all: {Strings.ShipCapital}, skill level 5"), (page.HasOwnRouteOptions, page.HasOwnShip, page.SharedRouteOptionsText, page.SharedShipText));

        // The shared options cannot be changed from here.
        page.Bridges = false;
        page.Skill = 1;
        Assert.Equal(new(), app.Settings.Current.Travel);

        (page.HasOwnRouteOptions, page.HasOwnShip) = (true, true);
        page.Mode = page.Modes.Single(mode => mode.Value == RouteMode.Safest);
        page.Size = page.Sizes.Single(size => size.Value == HoleSize.Large);
        page.Bridges = false;
        page.Ship = page.Ships.Single(ship => ship.Value == JumpClass.BlackOps);
        page.Skill = 9;
        (page.DangerZone, page.DangerJumps, page.Alerts) = (true, 3, false);
        var saved = app.Settings.Current.Characters![FakeLogs.Other];
        Assert.Equal((RouteMode.Safest, HoleSize.Large, false), (saved.RouteOptions!.Mode, saved.RouteOptions.Ship, saved.RouteOptions.Bridges));
        Assert.Equal((JumpClass.BlackOps, JumpDrive.BestSkill, true, 3, false), (saved.Jumps!.Ship, saved.Jumps.Skill, saved.DangerZone, saved.DangerJumps, saved.Alerts));
        Assert.Equal((RouteMode.Shortest, FakeLogs.Pilot), (routes.Settings.Mode, app.Live.Active));
        Assert.False(app.Settings.Current.Characters.ContainsKey(FakeLogs.Pilot));

        (page.HasOwnRouteOptions, page.HasOwnShip) = (false, false);
        saved = app.Settings.Current.Characters[FakeLogs.Other];
        Assert.Equal((null, null), (saved.RouteOptions, saved.Jumps));

        // Their own options come back, whether turned on here or in the panels.
        (page.HasOwnRouteOptions, page.HasOwnShip) = (true, true);
        Assert.Equal((RouteMode.Safest, false, JumpClass.BlackOps), (page.Mode!.Value, page.Bridges, page.Ship!.Value));
        app.Live.Activate(FakeLogs.Other);
        app.Live.Pin(FakeLogs.Other);
        (routes.HasOwnRouteOptions, app.Travel.Jumps.HasOwn) = (false, false);
        Assert.Equal((RouteMode.Shortest, true, true), (page.Mode!.Value, page.UsesSharedRouteOptions, page.IsSharedShip));
        (routes.HasOwnRouteOptions, app.Travel.Jumps.HasOwn) = (true, true);
        Assert.Equal((RouteMode.Safest, JumpClass.BlackOps), (page.Mode!.Value, page.Ship!.Value));
    }

    [Fact]
    public void The_list_can_be_searched_by_name_and_place_and_filtered()
    {
        using var session = new LiveSession();
        var window = session.App.Shell.Characters;
        session.App.Navigation.ShowCharacters(FakeLogs.Pilot);
        window.Search = "sECOND";
        Assert.Equal([FakeLogs.Other], window.Others.Items.Select(item => item.Name));
        Assert.Equal(FakeLogs.Pilot, window.SelectedId); // the page stays open
        window.Search = " jit ";
        Assert.Equal([FakeLogs.Pilot], window.Others.Items.Select(item => item.Name));
        window.Search = "nobody";
        Assert.Equal(Strings.NoCharacterFits, window.Nobody);
        window.Search = "";
        Assert.Equal((2, null), (window.Others.Count, window.Nobody));

        Pick(CharacterFilter.SignedIn);
        Assert.Equal(0, window.Others.Count);
        Pick(CharacterFilter.Attention);
        Assert.Equal(0, window.Others.Count);
        session.Live.Warn(FakeLogs.Other);
        Assert.Equal([FakeLogs.Other], window.Others.Items.Select(item => item.Name));
        Assert.Equal(Strings.CharacterWarned, window.Others.Items[0].Attention);
        Pick(CharacterFilter.Running);
        Assert.Equal(2, window.Others.Count);

        void Pick(CharacterFilter filter) => window.Filter = window.Filters.Single(choice => choice.Value == filter);
    }

    [Fact]
    public void A_client_without_a_character_is_not_somebody()
    {
        using var session = new LiveSession();
        var window = session.App.Shell.Characters;

        // What EVE writes before a character is selected.
        string line = new('-', 60);
        File.WriteAllText(Path.Combine(session.Logs.Game, $"{session.App.Time.GetUtcNow():yyyyMMdd_HHmmss}.txt"), $"{line}\r\n  Gamelog\r\n  Session Started: 2026.12.23 18:00:00\r\n{line}\r\n");
        session.App.Time.Advance(15);
        Assert.Equal((2, 2), (window.Characters.Length, session.Live.Characters.Length));
        Assert.Equal(FakeLogs.Pilot, session.Live.Active);
    }

    [Fact]
    public void Following_the_tab_and_a_destination_work_from_the_page()
    {
        using var session = new LiveSession();
        var app = session.App;
        app.Navigation.ShowCharacters(FakeLogs.Other);
        var page = app.Shell.Characters.SelectedCharacter!;
        Assert.Equal((false, Strings.TrackingNone), (page.IsFollowed, page.TrackingStatus.Text));
        page.IsFollowed = true;
        Assert.Equal((true, FakeLogs.Other, Strings.TrackingFollowed), (app.Maps.Map(app.Maps.Active).IsFollowing, app.Live.Active, page.TrackingStatus.Text));

        // The player moves the map away while no EVE window is in front.
        session.Windows.Now = session.Windows.Now with { Focused = null };
        bool told = false;
        page.PropertyChanged += (_, e) => told |= e.PropertyName == nameof(page.IsFollowed);
        app.Maps.Map(app.Maps.Active).IsFollowing = false;
        app.Time.Advance(1);
        Assert.Equal((true, false, Strings.TrackingActive), (told, page.IsFollowed, page.TrackingStatus.Text));

        Assert.True(page.IsOverview);
        page.ShowPermissionsCommand.Execute(null);
        page.IsPermissions = false; // sent by the button that is deselected
        Assert.True(app.Shell.Characters.Characters[0].IsPermissions);
        Assert.Equal(CharacterTab.Permissions, app.Settings.Current.CharacterWindow.Tab);

        app.Navigation.Select(FakeNewEden.Tama);
        Assert.Equal((true, "Set destination: Tama"), (page.HasSelectedSystem, page.DestinationText));
        app.Live.Activate(FakeLogs.Pilot);
        page.SetDestinationCommand.Execute(null);
        Assert.Equal((true, false), (page.HasRoute, app.Travel.Routes.HasStops(FakeLogs.Pilot)));
        page.ClearRouteCommand.Execute(null);
        Assert.False(page.HasRoute);
        page.ShowPlaceCommand.Execute(null);
        Assert.Equal("Amarr", app.Maps.Data[app.Navigation.Selected!.Value].Name.English);
    }

    [AvaloniaFact]
    public void Another_character_on_show_changes_nobodys_settings()
    {
        using var session = new LiveSession();
        var model = session.App.Shell.Characters;
        session.App.Navigation.ShowCharacters(FakeLogs.Other);
        var (first, second) = (model.Characters[0], model.Characters[1]);
        (first.HasOwnRouteOptions, first.HasOwnShip, first.DangerZone, first.DangerJumps) = (true, true, true, 3);
        first.Mode = first.Modes.Single(mode => mode.Value == RouteMode.Safest);
        first.Ship = first.Ships.Single(ship => ship.Value == JumpClass.BlackOps);
        first.Tab = CharacterTab.Navigation;
        var saved = session.App.Settings.Current.Characters;
        var window = new CharacterWindow { DataContext = model };
        window.Show();
        foreach (var shown in new[] { first, second, first, second, first })
        {
            model.Selected = shown;
            Dispatcher.UIThread.RunJobs();
            var view = window.GetVisualDescendants().OfType<CharacterPageView>().Single();
            Assert.Equal((shown == first, shown != first), (view.FindControl<RadioButton>("OwnWayButton")!.IsChecked, view.FindControl<RadioButton>("SharedShipButton")!.IsChecked));
            Assert.Equal(shown == first, view.FindControl<StackPanel>("WayPart")!.IsEffectivelyEnabled);
            Assert.Equal(shown == first ? first : null, window.GetVisualDescendants().OfType<ListBox>().First(list => list.IsEffectivelyVisible).SelectedItem is CharacterItem item && item == first ? item : null);
        }

        Assert.Same(saved, session.App.Settings.Current.Characters);

        // Both have their own options, and they differ.
        (second.HasOwnRouteOptions, second.HasOwnShip, second.Bridges, second.DangerJumps, second.Skill) = (true, true, false, 7, 2);
        second.Size = second.Sizes[^1];
        saved = session.App.Settings.Current.Characters;
        foreach (var shown in new[] { second, first, second, first })
        {
            model.Selected = shown;
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Same(saved, session.App.Settings.Current.Characters);
        window.GetVisualDescendants().OfType<RadioButton>().Single(button => button.Name == "SharedWayButton").IsChecked = true;
        Assert.False(first.HasOwnRouteOptions);
        window.Close();
    }

    [AvaloniaFact]
    public void The_window_has_a_list_a_box_or_a_summary_as_there_is_room()
    {
        using var session = new LiveSession();
        var model = session.App.Shell.Characters;
        session.App.Navigation.ShowCharacters(FakeLogs.Pilot);
        var window = new CharacterWindow { DataContext = model };
        window.Show();
        Assert.Equal((true, false, false, true), At(900));
        Assert.Equal((true, false, true, false), At(1200));
        Assert.Equal((false, true, false, true), At(480));
        model.Selected = model.Everyone;
        foreach (double width in new[] { 480.0, 1200 })
        {
            window.Width = width;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, window.GetVisualDescendants().OfType<EveryoneView>().Single().GetVisualDescendants().OfType<Button>().Count(button => button.Classes.Contains("row") && button.IsEffectivelyVisible));
        }

        window.Close();

        (bool List, bool Box, bool Summary, bool InUse) At(double width)
        {
            window.Width = width;
            Dispatcher.UIThread.RunJobs();
            return (Shows("Sidebar"), Shows("Selector"), Shows("SummaryPart"), Shows("InUsePart"));
        }

        bool Shows(string name) => window.GetVisualDescendants().OfType<Control>().Single(control => control.Name == name).IsEffectivelyVisible;
    }

    [Fact]
    public void A_page_follows_the_pin_the_overlay_and_the_route()
    {
        using var session = new LiveSession();
        var app = session.App;
        app.Navigation.ShowCharacters(FakeLogs.Other);
        var page = (CharacterItem)app.Shell.Characters.Selected;
        page.IsPinned = true;
        Assert.Equal((FakeLogs.Other, FakeLogs.Other, true), (app.Live.Pinned, app.Live.Active, page.IsActive));
        page.IsPinned = false;
        Assert.Null(app.Live.Pinned);

        page.HasOverlay = true;
        Assert.True(app.Overlays!.IsOpen(FakeLogs.Other));
        app.Overlays.Toggle(FakeLogs.Other);
        Assert.False(page.HasOverlay);

        Assert.DoesNotContain(page.Facts, fact => fact.Label == Strings.CharacterDestination);
        var facts = page.Facts;
        Assert.True(facts == page.Facts); // the same list, so the view does not recreate it
        bool told = false;
        page.PropertyChanged += (_, e) => told |= e.PropertyName == nameof(page.Facts);
        app.Live.Pin(FakeLogs.Pilot);
        app.Travel.Routes.SetDestination(FakeNewEden.Tama, FakeLogs.Other);
        Assert.True(told);
        Assert.StartsWith("Tama · Jumps: ", page.Facts.Single(fact => fact.Label == Strings.CharacterDestination).Value, StringComparison.Ordinal);
    }

    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("ru")]
    public void Every_page_fits_the_smallest_window_even_with_large_text(string language)
    {
        using var session = new LiveSession();
        Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo(language);
        Avalonia.Application.Current!.Resources["ControlContentThemeFontSize"] = 14.0 * 1.5;
        var model = session.App.Shell.Characters;
        session.App.Navigation.ShowCharacters(FakeLogs.Pilot);
        var page = (CharacterItem)model.Selected;
        (page.HasOwnShip, page.HasOwnRouteOptions) = (true, true);
        var window = new CharacterWindow { DataContext = model };
        window.Width = window.MinWidth;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(page, window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.Name == "CharacterBox").SelectedItem);
        foreach (var tab in Enum.GetValues<CharacterTab>())
        {
            page.Tab = tab;
            Dispatcher.UIThread.RunJobs();
            Fits<CharacterPageView>();
        }

        model.Selected = model.Everyone;
        Dispatcher.UIThread.RunJobs();
        Fits<EveryoneView>();
        model.Selected = model.SignIn;
        Dispatcher.UIThread.RunJobs();
        Fits<SignInView>();

        // A new character does not take the player to another page.
        model.Selected = page;
        using var third = session.Logs.Join("Local", "Third Example", 90000003);
        third.Arrive("Tama");
        session.App.Time.Advance(15);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((3, page), (model.Characters.Length, window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.Name == "CharacterBox").SelectedItem));
        Assert.Same(page, model.Selected);

        window.Close();
        Avalonia.Application.Current.Resources["ControlContentThemeFontSize"] = 14.0;
        Strings.Culture = System.Globalization.CultureInfo.GetCultureInfo("en");

        void Fits<T>()
            where T : UserControl
        {
            var view = window.GetVisualDescendants().OfType<T>().Single();
            Assert.All(view.GetVisualDescendants().OfType<Control>().Where(control => control is Button or ComboBox or NumericUpDown && control.IsEffectivelyVisible), control =>
                Assert.True(control.TranslatePoint(new(control.Bounds.Width, 0), window)!.Value.X <= window.MinWidth + 1, $"{control.Name} {control.GetType().Name} does not fit"));
        }
    }
}
