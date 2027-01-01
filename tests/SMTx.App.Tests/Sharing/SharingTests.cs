using System.Text.Json;
using SMTx.App.Alerts;
using SMTx.App.Characters;
using SMTx.App.Maps;
using SMTx.App.Overlay;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Sharing;
using SMTx.App.Tests.World;
using SMTx.App.World;
using SMTx.Core.Alerts;
using SMTx.Core.Routes;
using SMTx.Map;

namespace SMTx.App.Tests.Sharing;

public sealed class SharingTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("smtx-sharing").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_view_is_saved_under_a_name_and_shown_again()
    {
        var app = new TestApp(web: FakeNewEden.Make());
        var map = app.Panel<MapViewModel>("map");
        Assert.False(map.SaveViewCommand.CanExecute(null));
        map.Show(new("", ValueKind.Travel, BackgroundKind.Incursions));
        map.OwnName = " Roaming ";
        map.SaveViewCommand.Execute(null);
        Assert.Equal([new("Roaming", ValueKind.Travel, BackgroundKind.Incursions)], app.Settings.Current.Views!);

        map.Show(new("", ValueKind.Security));
        app.Shell.Find.Text = "On the map: Roaming";
        app.Shell.Find.Run();
        Assert.Equal((ValueKind.Travel, BackgroundKind.Incursions), (map.Value.Value, map.Background.Value));

        Assert.Single(map.OwnViews).Remove.Execute(null);
        Assert.Empty(map.OwnViews);
    }

    [Fact]
    public void A_shared_setup_has_nothing_private_and_is_added_to_what_is_there()
    {
        var secret = new AlertRule("secret", AlertTrigger.UnderAttack, Characters: ["Example Pilot"]);
        var from = new TestApp(new AppSettings
        {
            SignIn = new SignInSettings("example-client", Characters: [new SavedSignIn(90000001, "Example Pilot", "example-client")]),
            Logs = new(@"C:\Example\Logs", Channels: ["Example Intel"]),
            Views = [new("Roaming", ValueKind.Travel)],
            Alerts = new(Rules: [secret, new("mine", AlertTrigger.Report, Texts: ["Tama"])], Version: AlertSettings.CurrentVersion),
            Bookmarks = [new(FakeNewEden.Jita.Value, Note: "Home")],
        });
        var give = from.Options<SharingViewModel>("sharing");
        give.SaveCommand.Execute(null);
        Assert.DoesNotContain("Home", from.Services.File, StringComparison.Ordinal); // only when requested
        give.Bookmarks = true;
        give.SaveCommand.Execute(null);
        string file = from.Services.File!;
        Assert.All(new[] { "Example Pilot", "example-client", @"C:", "secret", "90000001" }, text => Assert.DoesNotContain(text, file, StringComparison.Ordinal));

        var to = new TestApp(new AppSettings { Logs = new(Channels: ["Other"]), Views = [new("Roaming", ValueKind.Intel), new("Mine", ValueKind.War)], Bookmarks = [new(FakeNewEden.Tama.Value)] });
        to.Services.File = file;
        var take = to.Options<SharingViewModel>("sharing");
        take.OpenCommand.Execute(null);
        Assert.Equal([Strings.OwnViews, Strings.SharingRules, Strings.SharingChannels, Strings.PanelBookmarks], take.Parts.Select(part => part.Name));
        Assert.Equal(["Other"], to.Settings.Current.Logs.Channels!); // nothing changes until the player confirms
        take.Parts[3].IsOn = false;
        take.TakeCommand.Execute(null);

        var now = to.Settings.Current;
        Assert.Equal([new("Roaming", ValueKind.Travel), new SavedView("Mine", ValueKind.War)], now.Views!);
        Assert.Equal(["Other", "Example Intel"], now.Logs.Channels!);
        Assert.Equal(["Tama"], now.Alerts.ActiveRules.Single(rule => rule.Id == "mine").Texts!);
        Assert.Contains(now.Alerts.ActiveRules, rule => rule.Id == "report"); // the player's own rules are kept
        Assert.Equal(FakeNewEden.Tama.Value, Assert.Single(now.Bookmarks!).System);
        Assert.False(take.HasParts);
    }

    [Theory]
    [InlineData("nothing")]
    [InlineData("{}")]
    [InlineData("""{"kind":"other","version":1}""")]
    [InlineData("""{"kind":"smtx-setup","version":1}""")]
    [InlineData("""{"kind":"smtx-setup","version":99}""")]
    [InlineData("""{"kind":"smtx-setup","version":2,"views":[{"name":"a","value":"Nonsense"}]}""")]
    public void Other_files_are_refused(string text)
    {
        var app = new TestApp();
        app.Services.File = text;
        var panel = app.Options<SharingViewModel>("sharing");
        panel.OpenCommand.Execute(null);
        Assert.False(panel.HasParts);
        Assert.StartsWith("The file could not be read", panel.News, StringComparison.Ordinal);
    }

    [Fact]
    public void Nonsense_in_a_shared_setup_is_left_out()
    {
        var setup = SharedSetup.Read("""
            {"kind":"smtx-setup","version":2,"views":[null,{"value":"War"},{"name":"b","value":77},{"name":"good","value":"War"}],
             "rules":[{"id":"a","trigger":"Report","jumps":-5,"sound":"C:\\bad.wav","quietSeconds":999999},{"trigger":"Report"},{"id":"c","trigger":99}],
             "channels":["",null,"Intel"],"bookmarks":[{"system":1},{"system":30000142}]}
            """, new TestApp().Maps.Data);
        Assert.Equal("good", Assert.Single(setup.Views!).Name);
        Assert.Equal((0, "woop", 3600), Assert.Single(setup.Rules!) is var rule ? (rule.Jumps, rule.Sound, rule.QuietSeconds) : default);
        Assert.Equal(["Intel"], setup.Channels!);
        Assert.Equal(30000142, Assert.Single(setup.Bookmarks!).System);
        Assert.Throws<JsonException>(() => SharedSetup.Read("null", new TestApp().Maps.Data));
    }

    [Fact]
    public async Task Everything_but_the_characters_comes_over_from_SMT()
    {
        Write("MapConfig_05.dat", """
            <?xml version="1.0" encoding="utf-8"?>
            <MapConfig xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
              <AlwaysOnTop>true</AlwaysOnTop><CloseToTray>true</CloseToTray><ShowTrueSec>false</ShowTrueSec><ShowJoveObservatories>false</ShowJoveObservatories>
              <IntelFreshTime>45</IntelFreshTime><IntelHistoricTime>99999</IntelHistoricTime><ZkillExpireTimeMinutes>600</ZkillExpireTimeMinutes><FleetMaxMembersPerSystem>9</FleetMaxMembersPerSystem>
              <DisableRoutePathAnimation>true</DisableRoutePathAnimation><JumpShipType>JF</JumpShipType>
              <PlayIntelSound>true</PlayIntelSound><PlaySoundOnlyInDangerZone>true</PlaySoundOnlyInDangerZone><FlashWindow>true</FlashWindow><PlayIntelSoundOnAlert>true</PlayIntelSoundOnAlert><IntelSoundVolume>0.25</IntelSoundVolume>
              <OverlayOpacity>0.7</OverlayOpacity><OverlayRange>8</OverlayRange><OverlayGathererMode>true</OverlayGathererMode>
              <ActiveColourScheme><Name>Default</Name>
                <NormalGateColour><A>255</A><R>72</R><G>61</G><B>139</B></NormalGateColour>
                <IntelOverlayColour><A>255</A><R>1</R><G>2</G><B>3</B></IntelOverlayColour>
              </ActiveColourScheme>
            </MapConfig>
            """);
        Write("JumpBridges_01.dat", "<ArrayOfJumpBridge><JumpBridge><From>1DQ1-A</From><FromID>1022734985679</FromID><To>T5ZI-S</To><ToID>0</ToID></JumpBridge><JumpBridge><From>Nowhere</From><To>Jita</To></JumpBridge></ArrayOfJumpBridge>");
        Write("IntelChannels.txt", "Example Intel\n\n");
        Write("IntelIgnoreFilters.txt", "Status\nBlue\n");
        Write("IntelClearFilters.txt", "Clr\nClear\n");
        Write("IntelAlertFilters.txt", "\nTama\n");
        Write("CynoBeacons.txt", "1DQ1-A\n");
        Write("InfrastructureUpgrades.txt", "1DH-SX\n1\tCynosural Suppression\tOnline\n");
        Directory.CreateDirectory(Path.Combine(_folder, "SMT_150"));
        Write(Path.Combine("SMT_150", "Anoms.dat"), """
            <AnomManager><Systems><item><key><string>Jita</string></key><value><AnomData><SystemName>Jita</SystemName><Anoms>
              <item><key><string>ABC-123</string></key><value><Anom><Name>Unstable Wormhole</Name><Signature>ABC-123</Signature><TimeFound>2026-12-23T10:00:00Z</TimeFound><Type>Wormhole</Type></Anom></value></item>
              <item><key><string>OLD-123</string></key><value><Anom><Name /><Signature>OLD-123</Signature><TimeFound>2025-01-01T10:00:00Z</TimeFound><Type>Data Site</Type></Anom></value></item>
            </Anoms></AnomData></value></item></Systems></AnomManager>
            """);

        // Opening this file fails, because it is locked.
        Write("Characters_03.dat", "<ESIRefreshToken>not-a-real-token</ESIRefreshToken>");
        using var locked = new FileStream(Path.Combine(_folder, "Characters_03.dat"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var app = new TestApp(platform: new Platform(FindSmt: () => _folder));
        var panel = app.Options<SharingViewModel>("sharing");
        Assert.Equal((_folder, false), (panel.SmtFolder, panel.HasParts));
        await panel.LookAtSmtCommand.ExecuteAsync(null);
        Assert.Equal("Unknown systems were left out: Nowhere", panel.News);
        Assert.Contains(Strings.SmtZones, panel.Parts.Single(part => part.Name == Strings.SharingRules).Detail, StringComparison.Ordinal);
        var before = app.Settings.Current;
        panel.TakeCommand.Execute(null);
        var now = app.Settings.Current;
        Assert.NotEqual(before, now);

        Assert.Equal((true, true, false), (now.Desktop.OnTop, now.Desktop.CloseToTray, now.Desktop.MinimiseToTray));
        Assert.Equal((false, SystemMarkers.All & ~SystemMarkers.JoveObservatories), (now.TrueSecurity, now.Layers.Markers));
        Assert.Equal((45, 120, 3600, 60, 9), (now.Live.FreshSeconds, now.Live.StaleSeconds, now.Live.HistoricSeconds, now.World.KillMinutes, now.Fleet.Names));
        Assert.Equal((false, new()), (now.Travel.AnimateRoute, now.Travel.Jumps)); // SMT never sets the ship
        Assert.Equal((0.7, 0.35, 8, OverlayMode.Gatherer), (now.Overlay.Strength, now.Overlay.Background, now.Overlay.Jumps, now.Overlay.Window("").Mode));

        var rules = now.Alerts.ActiveRules;
        Assert.Equal((0.25, AlertActions.Sound, AlertArea.DangerZone), (now.Alerts.Volume, rules.Single(rule => rule.Id == "report").Actions, rules.Single(rule => rule.Id == "report").Area));
        Assert.Equal((AlertActions.Flash, AlertArea.Anywhere), rules.Single(rule => rule.Id == "smt-flash") is var flash ? (flash.Actions, flash.Area) : default);
        Assert.Equal(["Tama"], rules.Single(rule => rule.Id == "smt-texts").Texts!);

        var theme = ColourSchemes.Current(now).Theme;
        Assert.Equal((new(1, 2, 3), MapTheme.Classic.Gate), (theme.Hostile, theme.Gate));
        Assert.Equal((30004759, 1022734985679, null), Assert.Single(now.Travel.Network!) is var bridge ? (bridge.A, bridge.AtA, bridge.AtB) : default);
        Assert.Equal([30004759], now.Travel.Beacons!);
        Assert.Equal(["Example Intel"], now.Logs.Channels!);
        Assert.Equal(["Blue"], now.Logs.Ignored!);
        Assert.Equal("Cynosural Suppression", Assert.Single(Assert.Single(app.World.Hubs.Systems).Value).Name);
        Assert.Equal("ABC-123", Assert.Single(app.Scans.Signatures.Of(FakeNewEden.Jita).Signatures).Id);
        Assert.Equal(new(), now.SignIn);

        // Again, after a change in SMT.
        Write("MapConfig_05.dat", "<MapConfig><PlayIntelSound>true</PlayIntelSound></MapConfig>");
        await panel.LookAtSmtCommand.ExecuteAsync(null);
        panel.TakeCommand.Execute(null);
        Assert.DoesNotContain(app.Settings.Current.Alerts.ActiveRules, rule => rule.Id.StartsWith("smt-", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_broken_file_of_SMT_does_not_stop_the_others()
    {
        Write("MapConfig_05.dat", "<MapConfig><AlwaysOnTop>true");
        Write("CynoBeacons.txt", "Jita");
        Write("JumpBridges_01.dat", "");
        Write("JumpBridges_01.dat.bak", "<ArrayOfJumpBridge><JumpBridge><From>1DQ1-A</From><To>T5ZI-S</To></JumpBridge></ArrayOfJumpBridge>");
        var app = new TestApp(platform: new Platform(FindSmt: () => _folder));
        var panel = app.Options<SharingViewModel>("sharing");
        await panel.LookAtSmtCommand.ExecuteAsync(null);
        Assert.Equal([Strings.SmtBridges, Strings.SmtBeacons], panel.Parts.Select(part => part.Name));
        Assert.StartsWith("MapConfig_05.dat: ", panel.News, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_empty_folder_says_so()
    {
        var app = new TestApp();
        app.Services.Folder = _folder;
        var panel = app.Options<SharingViewModel>("sharing");
        Assert.False(panel.HasSmt);
        await panel.ChooseSmtCommand.ExecuteAsync(null);
        Assert.Equal((Strings.SharingNothing, false), (panel.News, panel.HasParts));
    }

    private void Write(string name, string text) => File.WriteAllText(Path.Combine(_folder, name), text);
}
