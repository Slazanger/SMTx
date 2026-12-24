using SMTx.App.Details;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.App.Scans;
using SMTx.App.Settings;
using SMTx.App.Tests.Live;
using SMTx.App.Tests.World;
using SMTx.Core.Scans;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.Scans;

public sealed class ScanPanelTests : IDisposable
{
    private const string Two = "AAA-111\tCosmic Signature\tWormhole\tUnstable Wormhole\t100.0%\t4.21 AU\r\nBBB-222\tCosmic Signature\t\t\t0.0%\t12.3 AU";
    private const string Local = "Example Pilot\r\nOther Pilot\r\nThird Pilot\r\nNobody Known";

    private readonly FakeWeb _web = FakeNewEden.Make();
    private readonly string _folder = Directory.CreateTempSubdirectory("smtx-scans").FullName;

    public ScanPanelTests()
    {
        _web.Put("/universe/ids", """{"characters":[{"id":90000011,"name":"Example Pilot"},{"id":90000012,"name":"Other Pilot"},{"id":90000013,"name":"Third Pilot"}]}""");
        _web.Put("/characters/affiliation", """
            [{"character_id":90000011,"corporation_id":98000001,"alliance_id":99000001},{"character_id":90000012,"corporation_id":98000001,"alliance_id":99000001},{"character_id":90000013,"corporation_id":98000002,"alliance_id":99000002}]
            """);
        _web.Put("characterID/90000011/kills/", """{"shipsDestroyed":4,"shipsLost":8}""");
        _web.Put("characterID/90000012/kills/", """
            {"shipsDestroyed":600,"shipsLost":20,"soloKills":3,"iskDestroyed":1e12,"gangRatio":95,"soloRatio":1,"groups":{"834":{"shipsLost":9}},"topShips":[{"shipTypeID":587,"appearances":30}],"activity":{"1":{"18":9,"20":2}}}
            """);
        _web.Put("characterID/90000013/kills/", "{}");
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Signatures_go_to_the_selected_system_and_are_there_after_a_restart()
    {
        var app = new TestApp(folder: _folder);
        var panel = Show<SignaturesViewModel>(app, "signatures");
        Paste(app, Two);
        Assert.Equal(Strings.PasteNoSystem, panel.News);

        app.Navigation.Select(FakeNewEden.Tama);
        Paste(app, Two);
        Assert.Equal(("Tama", "2 signatures pasted, 2 of them new"), (panel.Title, panel.News));
        Assert.Equal([("AAA-111 · Wormhole", "Unstable Wormhole"), ("BBB-222 · Unknown", "")], panel.Items.Select(item => (item.Title, item.Text)));

        app.Time.Advance(600);
        Paste(app, "BBB-222\tCosmic Signature\tGas Site\tVital Core\t100.0%\t1 AU");
        Assert.Equal(["10 min ago · not in the last list", "10 min ago"], panel.Items.Select(item => item.Side));
        panel.CopyCommand.Execute(null);
        Assert.StartsWith("AAA-111\tCosmic Signature\tWormhole\t", app.Services.Copied, StringComparison.Ordinal);

        // Anomalies alone are no new list, and other text changes nothing.
        Paste(app, "CCC-333\tCosmic Anomaly\tCombat Site\tDrone Cluster\t100.0%\t1.00 AU");
        Assert.Equal((Strings.PasteOnlyAnomalies, 2), (panel.News, panel.Items.Count));
        Paste(app, "something else");
        Assert.Equal((Strings.PasteUnknown, 2), (panel.News, panel.Items.Count));

        Assert.Contains(app.Panel<DetailsViewModel>("details").News, fact => fact.Value == "Signatures: 2, wormholes: 1");
        app.Navigation.Select(FakeNewEden.Jita);
        Assert.Equal((true, "Tama"), (panel.IsEmpty, Assert.Single(panel.Others).Title));

        var next = new TestApp(folder: _folder);
        next.Navigation.Select(FakeNewEden.Tama);
        var later = Show<SignaturesViewModel>(next, "signatures");
        later.RemoveGoneCommand.Execute(null);
        Assert.Equal("BBB-222 · Gas Site", Assert.Single(later.Items).Title);
        later.Items[0].Open!.Execute(null);
        Assert.True(later.IsEmpty);
        Assert.Empty(new SignatureBook(_folder).Systems);
    }

    [Fact]
    public void Without_a_selection_signatures_belong_to_where_the_character_is()
    {
        using var session = new LiveSession();
        var panel = Show<SignaturesViewModel>(session.App, "signatures");
        Assert.Equal(("Jita", false), (panel.Title, panel.IsElsewhere));
        session.App.Navigation.Select(FakeNewEden.Tama);
        Assert.Equal($"{FakeLogs.Pilot} is in Jita", panel.Elsewhere);
        panel.GoToCharacterCommand.Execute(null);
        Assert.Equal(("Jita", false), (panel.Title, panel.IsElsewhere));
    }

    [Fact]
    public void A_broken_file_is_kept_and_reported()
    {
        File.WriteAllText(Path.Combine(_folder, "signatures.json"), "{ broken");
        var app = new TestApp(folder: _folder);
        Assert.Contains("signatures.json", Show<SignaturesViewModel>(app, "signatures").News, StringComparison.Ordinal);
        Assert.Equal("{ broken", File.ReadAllText(Path.Combine(_folder, "signatures.json.broken")));
    }

    [Fact]
    public void A_directional_scan_is_summed_up_by_class()
    {
        var app = new TestApp();
        var panel = Show<PilotsViewModel>(app, "local");
        Paste(app, "587\tone\tRifter\t12 km\r\n587\ttwo\tRifter\t-\r\n670\tpod\tCapsule\t-\r\n14\tTama - Star\tSun G5\t3.1 AU");
        Assert.Equal("Directional scan: 2 ships · 18:00", panel.ScanTitle);
        Assert.Equal(("2 × Frigate", "2 Rifter", "1 on grid"), (Assert.Single(panel.Ships).Title, panel.Ships[0].Text, panel.Ships[0].Side));
        Assert.Equal("Also there: 1 Capsule · 1 Sun G5", panel.Others);
    }

    [Fact]
    public void Pilots_are_grouped_and_zkillboard_is_asked_only_on_request()
    {
        var app = new TestApp(web: _web, folder: _folder);
        var panel = Show<PilotsViewModel>(app, "local");
        Paste(app, Local);
        app.Time.Advance(2);
        Assert.Equal(("4 pilots · 18:00", "EVE does not know these names: Nobody Known"), (panel.PilotsTitle, panel.Unknown));
        Assert.Equal([("2 × Example Alliance", "2 Example Corporation"), ("1 × Other Alliance", "1 unknown")], panel.Groups.Select(group => (group.Title, group.Text)));
        Assert.Equal(["Example Pilot", "Other Pilot", "Third Pilot"], panel.Pilots.Select(pilot => pilot.Name));
        Assert.Equal((0, "Ask zKillboard about them (3)"), (_web.Count("zkillboard.com/api"), panel.LookUpText));

        panel.LookUpCommand.Execute(null);
        Assert.True(panel.IsLooking);
        app.Time.Advance(5);
        Assert.Equal((3, false, null), (_web.Count("zkillboard.com/api"), panel.IsLooking, panel.LookUpText));
        Assert.Equal([("Other Pilot", "High threat (99) · may light a cyno"), ("Example Pilot", "Low threat (4)"), ("Third Pilot", Strings.PilotNoFights)], panel.Pilots.Select(pilot => (pilot.Name, pilot.Text)));

        panel.Pilots[0].Toggle.Execute(null);
        var details = panel.Pilots[0].Details!;
        Assert.Contains("Usually flies: Rifter", details.Text, StringComparison.Ordinal);
        Assert.Contains("9 of 20 losses", details.Text, StringComparison.Ordinal);
        Assert.Contains("this is a busy hour too", details.Text, StringComparison.Ordinal);
        Assert.Equal((24, true), (details.Hours.Count, details.Hours[18].IsNow));
        details.OpenEveWho.Execute(null);
        Assert.Equal("https://evewho.com/character/90000012", app.Services.Opened!.ToString());
        details.Notes.Single(note => note.Name == Strings.PilotGanker).IsOn = true;
        Assert.EndsWith("· Ganker", panel.Pilots[0].Text, StringComparison.Ordinal);

        panel.Groups[1].Show.Execute(null);
        Assert.Equal(("Other Alliance", "Third Pilot"), (panel.Filter, Assert.Single(panel.Pilots).Name));

        // Everything is still known after a restart, without a question.
        var next = new TestApp(web: _web, folder: _folder);
        var later = Show<PilotsViewModel>(next, "local");
        Paste(next, Local);
        Assert.Equal((null, "Other Pilot"), (later.LookUpText, later.Pilots[0].Name));
        Assert.EndsWith("· Ganker", later.Pilots[0].Text, StringComparison.Ordinal);
        later.Order = later.Orders.Single(order => order.Value == PilotOrder.Name);
        Assert.Equal("Example Pilot", later.Pilots[0].Name);
        Assert.Equal(3, _web.Count("zkillboard.com/api"));
    }

    [Fact]
    public async Task Asking_can_be_stopped()
    {
        var app = new TestApp(web: _web);
        var panel = Show<PilotsViewModel>(app, "local");
        Paste(app, Local);
        panel.LookUpCommand.Execute(null);
        var asking = panel.LookUpCommand.ExecutionTask!;
        panel.StopCommand.Execute(null);
        await asking.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken); // a stopped pause ends on another thread
        app.Time.Advance(10);
        Assert.Equal((1, false, "Ask zKillboard about them (2)"), (_web.Count("zkillboard.com/api"), panel.IsLooking, panel.LookUpText));
    }

    [Fact]
    public void The_own_characters_are_friends()
    {
        _web.Put("/universe/ids", $$"""{"characters":[{"id":90000011,"name":"{{FakeLogs.Pilot}}"},{"id":90000012,"name":"Other Pilot"}]}""");
        using var session = new LiveSession(_web);
        var panel = Show<PilotsViewModel>(session.App, "local");
        Paste(session.App, $"{FakeLogs.Pilot}\r\nOther Pilot");
        Assert.Equal("Other Pilot", Assert.Single(panel.Pilots).Name);
        Assert.StartsWith("1 friends", panel.Hidden, StringComparison.Ordinal);
        Assert.Equal("Ask zKillboard about them (1)", panel.LookUpText);
        panel.ShowFriends = true;
        Assert.Equal((2, null), (panel.Pilots.Count, panel.Hidden));
    }

    [Fact]
    public void Without_internet_it_says_so()
    {
        var app = new TestApp();
        var panel = Show<PilotsViewModel>(app, "local");
        Paste(app, Local);
        Assert.Equal((Strings.LensNoInternet, null), (panel.News, panel.LookUpText));
    }

    private static T Show<T>(TestApp app, string id)
        where T : SMTx.App.Panels.PanelViewModel
    {
        var panel = app.Panel<T>(id);
        panel.Appear(true);
        return panel;
    }

    private static void Paste(TestApp app, string text)
    {
        app.Services.Clipboard = text;
        app.Shell.Find.OpenCommand.Execute(null);
        app.Shell.Find.Text = Strings.PasteClipboard;
        app.Shell.Find.Run();
    }
}
