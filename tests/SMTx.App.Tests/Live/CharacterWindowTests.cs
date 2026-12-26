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
        Assert.Equal((true, FakeLogs.Pilot, 3), (window.IsOpen, window.SelectedId, window.Pages.Count));
        session.App.Panel<CharactersViewModel>("characters").Items.Single(item => item.Name == FakeLogs.Other).ManageCommand.Execute(null);
        Assert.Equal(FakeLogs.Other, window.SelectedId);
        window.Close();
        navigation.ShowCharacters();
        Assert.Equal((FakeLogs.Other, 3), (window.SelectedId, asked));
        navigation.ShowCharacters(CharacterWindowViewModel.SignInPage);
        Assert.Same(window.SignIn, window.Selected);
        navigation.ShowCharacters("Nobody Known");
        Assert.Same(window.SignIn, window.Selected);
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
        Assert.Equal((false, false, $"As for everybody: {Strings.RouteShortest}", $"As for everybody: {Strings.ShipCapital}, skill level 5"), (page.HasOwnWay, page.HasOwnShip, page.SharedWayText, page.SharedShipText));

        // What everybody shares cannot be changed from here.
        page.Bridges = false;
        page.Skill = 1;
        Assert.Null(app.Settings.Current.Travel);

        (page.HasOwnWay, page.HasOwnShip) = (true, true);
        page.Mode = page.Modes.Single(mode => mode.Value == RouteMode.Safest);
        page.Size = page.Sizes.Single(size => size.Value == HoleSize.Large);
        page.Bridges = false;
        page.Ship = page.Ships.Single(ship => ship.Value == JumpClass.BlackOps);
        page.Skill = 9;
        (page.DangerZone, page.DangerJumps, page.Alerts) = (true, 3, false);
        var saved = app.Settings.Current.Characters![FakeLogs.Other];
        Assert.Equal((RouteMode.Safest, HoleSize.Large, false), (saved.Way!.Mode, saved.Way.Ship, saved.Way.Bridges));
        Assert.Equal((JumpClass.BlackOps, JumpDrive.BestSkill, true, 3, false), (saved.Jumps!.Ship, saved.Jumps.Skill, saved.DangerZone, saved.DangerJumps, saved.Alerts));
        Assert.Equal((RouteMode.Shortest, FakeLogs.Pilot), (routes.Settings.Mode, app.Live.Active));
        Assert.False(app.Settings.Current.Characters.ContainsKey(FakeLogs.Pilot));

        (page.HasOwnWay, page.HasOwnShip) = (false, false);
        saved = app.Settings.Current.Characters[FakeLogs.Other];
        Assert.Equal((null, null), (saved.Way, saved.Jumps));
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
        Assert.True(facts == page.Facts); // the same list, so that the view does not make it again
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
        (page.HasOwnShip, page.HasOwnWay) = (true, true);
        var window = new CharacterWindow { DataContext = model };
        window.Width = window.MinWidth;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(page, window.GetVisualDescendants().OfType<ListBox>().Single().SelectedItem);
        Fits<CharacterPageView>();
        model.Selected = model.SignIn;
        Dispatcher.UIThread.RunJobs();
        Fits<SignInView>();

        // Somebody new does not take the player to another page.
        model.Selected = page;
        using var third = session.Logs.Join("Local", "Third Example", 90000003);
        third.Arrive("Tama");
        session.App.Time.Advance(15);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((4, page), (model.Pages.Count, window.GetVisualDescendants().OfType<ListBox>().Single().SelectedItem));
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
