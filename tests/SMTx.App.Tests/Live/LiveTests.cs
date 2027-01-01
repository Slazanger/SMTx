using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Details;
using SMTx.App.Events;
using SMTx.App.GameLog;
using SMTx.App.Intel;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Settings;
using SMTx.App.Setup;
using SMTx.Core.Alerts;
using SMTx.Core.Intel;
using SMTx.Core.Maps;
using SMTx.Core.Sources;
using SMTx.Eve.ClientLogs;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Live;

public sealed class LiveTests
{
    private const string Hit = "<color=0xffcc0000><b>57</b> <color=0x77ffffff><font size=10>from</font> <b><color=0xffffffff>Example Hostile</b><font size=10><color=0x77ffffff> - Hits";
    private static readonly SystemId Perimeter = new(30000144), Amarr = new(30002187);

    [AvaloniaFact]
    public void A_report_gets_from_the_log_to_the_map()
    {
        using var session = new LiveSession();
        var map = session.App.Maps.Map("map");
        Assert.Equal(SourceState.Live, session.Live.Status.State);
        Assert.Equal([TestApp.Jita, Amarr], map.Live.Characters.Select(character => character.System));

        session.Say("Perimeter +3");
        Assert.Equal(new HostileMark(Perimeter, IntelAge.Fresh, 3, false, false), Assert.Single(map.Live.Hostiles));
        session.App.Time.Advance(60);
        Assert.Equal(IntelAge.Stale, Assert.Single(map.Live.Hostiles).Age);
        session.App.Time.Advance(300);
        Assert.Equal(IntelAge.Historic, Assert.Single(map.Live.Hostiles).Age);
        session.App.Time.Advance(600);
        Assert.Empty(map.Live.Hostiles);

        session.Say("Perimeter loki");
        session.Say("Perimeter clear");
        Assert.True(Assert.Single(map.Live.Hostiles).IsClear);
    }

    [AvaloniaFact]
    public void A_quiet_second_changes_nothing_on_the_map()
    {
        using var session = new LiveSession();
        session.Say("Perimeter +3");
        int changes = 0;
        session.Live.MarksChanged += () => changes++;
        session.App.Time.Advance(5);
        Assert.Equal(0, changes);
    }

    [AvaloniaFact]
    public void The_map_follows_the_character_whose_window_is_used()
    {
        using var session = new LiveSession();
        var map = session.App.Maps.Map("map");
        map.Resize(new SkiaSharp.SKSizeI(800, 600));
        session.App.Panel<MapViewModel>("map").IsFollowing = true;
        Assert.Equal(FakeLogs.Pilot, session.Live.Active);

        session.Windows.Now = session.Windows.Now with { Focused = FakeLogs.Other };
        session.App.Time.Advance(1.1);
        Assert.Equal((FakeLogs.Other, true, Amarr), (session.Live.Active, map.IsFollowing, session.App.Navigation.Selected));

        // Nothing changes when another program is in front.
        session.Windows.Now = session.Windows.Now with { Focused = null };
        session.App.Time.Advance(1.1);
        Assert.Equal(FakeLogs.Other, session.Live.Active);

        session.App.Settings.Change(s => s with { Live = new LiveMapSettings(FollowWindow: false) });
        session.Windows.Now = session.Windows.Now with { Focused = FakeLogs.Pilot };
        session.App.Time.Advance(1.1);
        Assert.Equal(FakeLogs.Other, session.Live.Active);
    }

    [AvaloniaFact]
    public void The_danger_zone_goes_with_the_character()
    {
        using var session = new LiveSession();
        var pilot = session.App.Characters[0];
        Assert.Empty(session.Live.Marks.Danger);
        pilot.DangerZone = true;
        pilot.DangerJumps = 1;
        Assert.Contains(TestApp.Jita, session.Live.Marks.Danger);
        Assert.Contains(Perimeter, session.Live.Marks.Danger);
        int around = session.Live.Marks.Danger.Length;

        session.Local.Arrive("Perimeter");
        session.App.Time.Advance(1);
        Assert.Contains(Perimeter, session.Live.Marks.Danger);
        Assert.NotEqual(around, session.Live.Marks.Danger.Length);
        pilot.DangerJumps = 500;
        Assert.Equal(CharacterSettings.MostJumps, pilot.DangerJumps);
    }

    [AvaloniaFact]
    public void The_feed_sorts_and_filters()
    {
        using var session = new LiveSession();
        var feed = session.App.Panel<IntelViewModel>("intel");
        Assert.NotNull(feed.Empty);
        session.Say("Perimeter +3 https://example.com/scan", "A");
        session.Say("Amarr loki", "B");
        session.Say("Tama?", "C");
        Assert.Equal(["Tama", "Amarr", "Perimeter"], feed.Items.Select(item => item.Place));
        Assert.Null(feed.Empty);
        Assert.True(feed.Items[2].HasLink);

        feed.HideQuiet = true;
        feed.NearestFirst = true;
        Assert.Equal(["Amarr", "Perimeter"], feed.Items.Select(item => item.Place));
        feed.Distance = feed.Distances.Single(choice => choice.Jumps == 0);
        Assert.Equal(["Amarr"], feed.Items.Select(item => item.Place));

        feed.Items[0].Show.Execute(null);
        Assert.Equal(Amarr, session.App.Navigation.Selected);
        Assert.True(session.App.Panel<DetailsViewModel>("details").Reports.HasAny);
        feed.ClearCommand.Execute(null);
        Assert.Empty(feed.Items);
        Assert.Empty(session.Live.Marks.Hostiles);
    }

    [AvaloniaFact]
    public void A_report_alerts_as_the_rules_say()
    {
        using var session = new LiveSession(null, new AlertRule("near", AlertTrigger.Report, Area: AlertArea.Jumps, Jumps: 1,
            Actions: AlertActions.Sound | AlertActions.Speech | AlertActions.Flash | AlertActions.Notification));
        session.Say("Tama +3");
        session.Say("Perimeter?");
        Assert.Equal((0, 0), (session.Sounds.Played, session.Notifier.Shown.Count));

        session.Say("Perimeter +3");
        Assert.Equal((1, 1, 1), (session.Sounds.Played, session.Flasher.Flashed, session.Speaker.Spoken.Count));
        Assert.Contains("Perimeter", session.Speaker.Spoken[0], StringComparison.Ordinal);
        session.Notifier.Shown[0].Open();
        Assert.Equal(Perimeter, session.App.Navigation.Selected);

        session.App.Options<AlertsViewModel>("alerts").Muted = true;
        session.Say("Amarr +3");
        Assert.Equal((1, 2, 2), (session.Sounds.Played, session.Flasher.Flashed, session.Notifier.Shown.Count));
    }

    [AvaloniaFact]
    public void Alerts_can_be_off_for_one_character()
    {
        using var session = new LiveSession(null,
            new AlertRule("near", AlertTrigger.Report, Area: AlertArea.Jumps, Jumps: 1, Actions: AlertActions.Notification),
            new AlertRule("hit", AlertTrigger.UnderAttack, Actions: AlertActions.Notification));
        var pilot = session.App.Characters.Single(item => item.Name == FakeLogs.Pilot);
        var alerts = session.App.Options<AlertsViewModel>("alerts");
        Assert.Equal((true, null), (pilot.Alerts, alerts.OffFor));

        pilot.Alerts = false;
        Assert.Equal($"Alerts about {FakeLogs.Pilot} are off. Turn them on in the Characters window.", alerts.OffFor);
        session.Say("Perimeter +3");
        session.Happen("combat", Hit);
        Assert.Empty(session.Notifier.Shown);
        Assert.True(pilot.HasWarning); // the map still shows it

        session.Say("Amarr +3"); // where the other character is
        Assert.Single(session.Notifier.Shown);
        pilot.Alerts = true;
        session.App.Time.Advance(120);
        session.Happen("combat", Hit);
        Assert.Equal((2, null), (session.Notifier.Shown.Count, alerts.OffFor));
    }

    [AvaloniaFact]
    public void Where_nothing_can_speak_a_sound_plays()
    {
        using var session = new LiveSession(null, new AlertRule("spoken", AlertTrigger.Report, Actions: AlertActions.Speech));
        session.Say("Perimeter +3");
        Assert.Equal(0, session.Sounds.Played);
        session.Speaker.HasVoice = false;
        session.Say("Amarr +3");
        Assert.Equal(1, session.Sounds.Played);
    }

    [AvaloniaFact]
    public void Decloaking_warns_until_the_character_moves()
    {
        using var session = new LiveSession();
        session.Happen("notify", "Your cloak deactivates due to proximity to a nearby Stargate.");
        Assert.True(Assert.Single(session.Notifier.Shown).IsUrgent);
        Assert.True(session.Live.Marks.Characters[0].HasWarning);
        Assert.True(Assert.Single(session.App.Panel<GameLogViewModel>("game-log").Items).IsImportant);

        session.Local.Arrive("Perimeter");
        session.App.Time.Advance(1);
        Assert.False(session.Live.Marks.Characters[0].HasWarning);
    }

    [AvaloniaFact]
    public void The_game_log_can_leave_out_combat_and_attacks_do_not_alert_at_first()
    {
        using var session = new LiveSession();
        session.Happen("combat", Hit);
        session.Happen("notify", "Ship stopping");
        Assert.Empty(session.Notifier.Shown);
        Assert.True(session.Live.Marks.Characters[0].HasWarning);

        // Still in the same fight, but in another system.
        session.Local.Arrive("Perimeter");
        session.App.Time.Advance(1);
        Assert.False(session.Live.Marks.Characters[0].HasWarning);
        session.Happen("combat", Hit);
        Assert.True(session.Live.Marks.Characters[0].HasWarning);
        session.App.Panel<GameLogViewModel>("game-log").ClearCommand.Execute(null);
        session.Happen("combat", Hit);
        session.Happen("notify", "Ship stopping");
        var log = session.App.Panel<GameLogViewModel>("game-log");
        Assert.Equal(["Ship stopping", "57 from Example Hostile - Hits"], log.Items.Select(item => item.Text));
        session.App.Options<GameLogOptionsViewModel>("game-log").ShowCombat = false;
        Assert.Single(log.Items);
    }

    [AvaloniaFact]
    public void Rules_can_be_added_changed_removed_and_reset()
    {
        using var session = new LiveSession();
        var panel = session.App.Options<AlertsViewModel>("alerts");
        panel.AddRuleCommand.Execute(null);
        var mine = panel.Rules[^1];
        mine.Texts = "titan\n\n dread ";
        mine.Area = mine.Areas.Single(area => area.Value == AlertArea.DangerZone);
        mine.Speaks = true;
        var saved = session.App.Settings.Current.Alerts.Rules![^1];
        Assert.Equal(["titan", "dread"], saved.Texts);
        Assert.Equal((AlertArea.DangerZone, AlertActions.Sound | AlertActions.Speech), (saved.Area, saved.Actions));
        mine.RemoveCommand.Execute(null);
        Assert.Equal(AlertRule.Defaults.Count, panel.Rules.Length);
        panel.ResetRulesCommand.Execute(null);
        Assert.Null(session.App.Settings.Current.Alerts.Rules);
    }

    [AvaloniaFact]
    public async Task Setup_finds_the_folder_chooses_channels_and_shows_that_messages_arrive()
    {
        using var session = new LiveSession();
        using var trade = session.Logs.Join("Example Trade");
        var setup = session.App.Options<SetupViewModel>(SetupViewModel.PanelId);
        await setup.LoadChannelsCommand.ExecuteAsync(null);
        Assert.False(setup.HasHeard);
        session.Say("hello");
        Assert.True(setup.HasHeard);

        Assert.True(setup.Channels.Single(channel => channel.Name == "Example Intel").IsRead);
        setup.Channels.Single(channel => channel.Name == "Example Trade").Add.Execute(null);
        Assert.Equal(["Int", "Example Trade"], session.App.Settings.Current.Logs.Channels);
        Assert.True(setup.Channels.Single(channel => channel.Name == "Example Trade").IsRead);

        session.App.Services.Folder = Path.GetTempPath();
        await setup.ChooseFolderCommand.ExecuteAsync(null);
        Assert.NotNull(setup.FolderProblem);
        Assert.Equal(session.Logs.Folder, session.Live.Folder);
        session.App.Services.Folder = session.Logs.Chat; // one folder too deep
        await setup.ChooseFolderCommand.ExecuteAsync(null);
        Assert.Null(setup.FolderProblem);
        Assert.Equal(session.Logs.Folder, session.App.Settings.Current.Logs.Folder);
    }

    [AvaloniaFact]
    public async Task Old_logs_are_deleted_only_after_the_player_said_yes()
    {
        using var session = new LiveSession();
        string old;
        using (var log = session.Logs.Join("Local", hoursAgo: 24 * 40))
        {
            old = log.Path;
        }

        File.SetLastWriteTimeUtc(old, session.App.Time.GetUtcNow().AddDays(-40).UtcDateTime);
        var setup = session.App.Options<SetupViewModel>(SetupViewModel.PanelId);
        Assert.False(setup.DeleteOldLogsCommand.CanExecute(null));
        await setup.FindOldLogsCommand.ExecuteAsync(null);
        Assert.True(setup.IsAsking && File.Exists(old));
        setup.KeepOldLogsCommand.Execute(null);
        Assert.False(setup.DeleteOldLogsCommand.CanExecute(null));

        await setup.FindOldLogsCommand.ExecuteAsync(null);
        await setup.DeleteOldLogsCommand.ExecuteAsync(null);
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(session.Local.Path));
    }

    [AvaloniaFact]
    public void Every_live_setting_is_saved()
    {
        var settings = new AppSettings(
            Logs: new LogSettings("folder", ["a"], ["b"], ["c"], true), Live: new LiveMapSettings(1, 2, 3, false), Layers: new(CharacterNames: false, OfflineCharacters: false, Homes: true, Clones: true), Feed: new FeedSettings(5, true, true, false, false, EventMode.Grouped, EventKind.PodLost, 15, EventMode.Feed, EventMode.Grouped),
            Characters: new Dictionary<string, CharacterSettings> { [FakeLogs.Pilot] = new(true, 3) }, Alerts: new AlertSettings(0.25, true, AlertRule.Defaults));
        string json = System.Text.Json.JsonSerializer.Serialize(settings, SettingsJson.Default.AppSettings);
        var read = System.Text.Json.JsonSerializer.Deserialize(json, SettingsJson.Default.AppSettings)!;
        Assert.Equal(json, System.Text.Json.JsonSerializer.Serialize(read, SettingsJson.Default.AppSettings));
        Assert.Equal((settings.Live, settings.Feed, new CharacterSettings(true, 3)), (read.Live, read.Feed, read.Characters![FakeLogs.Pilot]));
        Assert.Equal(AlertRule.Defaults, read.Alerts.Rules);
    }

    [AvaloniaTheory]
    [InlineData("intel")]
    [InlineData("game-log")]
    [InlineData("details")]
    [InlineData("bookmarks")]
    [InlineData("kills")]
    [InlineData("camps")]
    [InlineData("sovereignty")]
    [InlineData("conflicts")]
    [InlineData("alerts", true)]
    [InlineData("eve-logs", true)]
    [InlineData("general", true)]
    [InlineData("map", true)]
    [InlineData("colours", true)]
    [InlineData("characters", true)]
    [InlineData("kills", true)]
    [InlineData("sovereignty", true)]
    [InlineData("game-log", true)]
    [InlineData("about", true)]
    [InlineData("licences", true)]
    public void Every_panel_can_be_shown_at_phone_width(string id, bool isOptions = false)
    {
        using var session = new LiveSession(World.FakeNewEden.Make(), new AppSettings { Bookmarks = [new(Perimeter.Value, Note: "A note that is long enough to need more than one line here", Alerts: true)] });
        session.App.Navigation.Select(Perimeter);
        session.Say("Perimeter Example Hostile +3 https://example.com/scan");
        session.Happen("notify", "Your cloak deactivates due to proximity to a nearby Stargate.");
        var window = new Window { Width = 360, Height = 800, Content = isOptions ? session.App.Shell.Options.Find(id) : session.App.Shell.Panels.Find(id)!.Content, FontSize = 28 };
        window.Show();
        session.App.Time.Advance(2);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.All(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && text.Bounds.Width > 0), text =>
            Assert.True(text.Bounds.Width <= 360, $"\"{text.Text}\" is {text.Bounds.Width} wide"));
        window.Close();
    }

    [AvaloniaFact]
    public void Messages_stack_go_away_and_tell_when_they_are_clicked()
    {
        var time = new ManualTime();
        using var toasts = new ToastNotifier(() => null, time);
        for (int i = 0; i < 6; i++)
        {
            toasts.Notify($"Alert {i}", "text", false, () => { });
        }

        Assert.Equal(4, toasts.Shown.Count);
        time.Advance(9);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Empty(toasts.Shown);
    }

    [Theory]
    [InlineData("EVE - Example Capsuleer", "Example Capsuleer")]
    [InlineData("EVE", null)]
    [InlineData("EVE - ", null)]
    [InlineData("EVE Launcher", null)]
    public void The_title_of_a_window_tells_the_character(string title, string? character) => Assert.Equal(character, EveWindows.CharacterIn(title));

    [Fact]
    public void Every_sound_is_a_wav_file_and_volume_makes_it_quieter()
    {
        Assert.All(Sounds.All, sound =>
        {
            byte[] loud = Sounds.Make(sound.Id, 1), quiet = Sounds.Make(sound.Id, 0.2);
            Assert.Equal("RIFF"u8.ToArray(), loud[..4]);
            Assert.True(Peak(loud) > 4 * Peak(quiet));
        });

        static int Peak(byte[] wav) => Enumerable.Range(22, (wav.Length / 2) - 22).Max(i => Math.Abs((int)BitConverter.ToInt16(wav, i * 2)));
    }
}
