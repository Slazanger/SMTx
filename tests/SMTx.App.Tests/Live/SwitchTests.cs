using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SMTx.App.Characters;
using SMTx.App.Details;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Shell;
using SMTx.App.Tests.World;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Live;

public sealed class SwitchTests
{
    [Fact]
    public void A_pinned_character_stays_whatever_window_is_used()
    {
        using var session = new LiveSession();
        var switcher = session.App.Shell.Switch;
        Assert.Equal((FakeLogs.Pilot, "Jita · client running", false, true), (switcher.Name, switcher.Place, switcher.IsPinned, switcher.HasSeveral));
        switcher.HasPin = true;
        Use(session, FakeLogs.Other);
        Assert.Equal((FakeLogs.Pilot, true), (session.Live.Active, switcher.IsPinned));

        // Picking a character by hand pins that character instead.
        Choice(switcher, FakeLogs.Other).PickCommand.Execute(null);
        Use(session, FakeLogs.Pilot);
        Assert.Equal((FakeLogs.Other, FakeLogs.Other, true), (session.Live.Active, session.Live.Pinned, switcher.IsPinned));
        Assert.Contains(session.App.Characters, item => item.IsActive && item.ActiveText == "Active (pinned)");

        switcher.HasPin = false;
        session.App.Time.Advance(1.1);
        Assert.Equal((FakeLogs.Pilot, false), (session.Live.Active, switcher.IsPinned));
    }

    [Fact]
    public void Without_a_pin_a_pick_holds_until_another_EVE_window_is_used()
    {
        using var session = new LiveSession();
        Use(session, null);
        Choice(session.App.Shell.Switch, FakeLogs.Other).PickCommand.Execute(null);
        session.App.Time.Advance(5);
        Assert.Equal((FakeLogs.Other, null), (session.Live.Active, session.Live.Pinned));
        Use(session, FakeLogs.Pilot);
        Assert.Equal(FakeLogs.Pilot, session.Live.Active);
    }

    [Fact]
    public void A_pin_is_still_there_after_a_restart()
    {
        using var session = new LiveSession(new AppSettings { Live = new LiveMapSettings(Pinned: FakeLogs.Other) });
        Assert.Equal((FakeLogs.Other, true), (session.Live.Active, session.App.Shell.Switch.IsPinned));
    }

    [Fact]
    public void A_pinned_character_that_nobody_has_seen_yet_does_not_leave_the_app_without_one()
    {
        using var session = new LiveSession(new AppSettings { Live = new LiveMapSettings(Pinned: "Third Example") });
        var switcher = session.App.Shell.Switch;
        Assert.Equal((FakeLogs.Pilot, true, false), (session.Live.Active, switcher.HasPin, switcher.IsPinned));
        Assert.Contains("Third Example", switcher.PinText, StringComparison.Ordinal);

        using var third = session.Logs.Join("Local", "Third Example", 90000003);
        third.Arrive("Tama");
        session.App.Time.Advance(15);
        Assert.Equal(("Third Example", true), (session.Live.Active, switcher.IsPinned));
    }

    [Fact]
    public void Opening_an_alert_shows_its_character_without_moving_the_pin()
    {
        using var session = new LiveSession();
        session.Live.Activate(FakeLogs.Other);
        session.Live.Pin(FakeLogs.Other);
        session.Happen("notify", "Your cloak deactivates due to proximity to a nearby Stargate.");
        session.Notifier.Shown.Single().Open();
        Assert.Equal((FakeLogs.Other, FakeLogs.Other, TestApp.Jita), (session.Live.Active, session.Live.Pinned, session.App.Navigation.Selected));
        Assert.False(session.Live.HasWarning(FakeLogs.Pilot));
    }

    [Fact]
    public void Commands_say_for_whom_they_are_once_there_are_several()
    {
        using var session = new LiveSession();
        session.App.Navigation.Select(FakeNewEden.Tama);
        var actions = session.App.Panel<DetailsViewModel>("details").Actions;
        Assert.Equal($"Set destination for {FakeLogs.Pilot}", actions.DestinationText);
        var told = new List<string?>();
        actions.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        session.Live.Activate(FakeLogs.Other);
        Assert.Equal(($"Add waypoint for {FakeLogs.Other}", $"Clear route for {FakeLogs.Other}"), (actions.WaypointText, actions.ClearText));
        Assert.Contains(nameof(actions.DestinationText), told);

        Assert.Equal(Strings.SetDestination, new TestApp().Panel<DetailsViewModel>("details").Actions.DestinationText);
    }

    [AvaloniaFact]
    public void The_box_in_the_window_shows_and_changes_the_active_character()
    {
        using var session = new LiveSession();
        var (window, box) = Show(session.App);
        Assert.Equal((true, FakeLogs.Pilot, 2), (box.IsVisible, (box.SelectedItem as CharacterChoice)?.Name, box.ItemCount));

        box.SelectedItem = box.Items.OfType<CharacterChoice>().Single(choice => choice.Name == FakeLogs.Other);
        Assert.Equal(FakeLogs.Other, session.Live.Active);
        Use(session, FakeLogs.Pilot);
        Assert.Equal(FakeLogs.Pilot, (box.SelectedItem as CharacterChoice)?.Name);

        // A new character changes the list, but not who is active.
        using var third = session.Logs.Join("Local", "Third Example", 90000003);
        third.Arrive("Tama");
        Use(session, null);
        session.App.Time.Advance(15);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((3, FakeLogs.Pilot, FakeLogs.Pilot), (box.ItemCount, (box.SelectedItem as CharacterChoice)?.Name, session.Live.Active));
        window.Close();
    }

    [AvaloniaFact]
    public void Without_characters_there_is_nothing_to_switch()
    {
        var app = new TestApp();
        var switcher = app.Shell.Switch;
        Assert.Equal((false, false, 0, null, Strings.NoCharacters), (switcher.HasActive, switcher.HasPin, switcher.Choices.Length, switcher.Selected, switcher.Hint));
        var (window, box) = Show(app);
        Assert.False(box.IsVisible);
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == Strings.NoCharacter && text.IsEffectivelyVisible);
        window.Close();
    }

    [Fact]
    public void The_options_decide_whether_the_EVE_window_changes_the_active_character()
    {
        using var session = new LiveSession();
        var options = session.App.Options<CharacterOptionsViewModel>("characters");
        Assert.Equal((true, true), (options.CanFollowWindow, options.FollowWindow));

        options.FollowWindow = false;
        Use(session, FakeLogs.Other);
        Assert.Equal(FakeLogs.Pilot, session.Live.Active);
        options.FollowWindow = true;
        session.App.Time.Advance(1.1);
        Assert.Equal(FakeLogs.Other, session.Live.Active);

        Assert.False(new TestApp().Options<CharacterOptionsViewModel>("characters").CanFollowWindow);
    }

    private static (Window Window, ListBox Box) Show(TestApp app)
    {
        var window = new Window { Width = 1200, Height = 800, Content = new ShellView { DataContext = app.Shell } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var flyout = (Flyout)window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "CharacterButton").Flyout!;
        flyout.ShowAt(window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "CharacterButton"));
        Dispatcher.UIThread.RunJobs();
        return (window, ((Control)flyout.Content!).GetLogicalDescendants().OfType<ListBox>().Single(box => box.Name == "CharacterBox"));
    }

    private static CharacterChoice Choice(CharacterSwitchViewModel switcher, string name) => switcher.Choices.Single(choice => choice.Name == name);

    private static void Use(LiveSession session, string? window)
    {
        session.Windows.Now = session.Windows.Now with { Focused = window };
        session.App.Time.Advance(1.1);
    }
}
