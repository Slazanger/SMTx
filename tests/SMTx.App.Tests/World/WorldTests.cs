using System.Net;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Sources;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

public sealed class WorldTests
{
    private const string Status = """{"players":23456,"server_version":"3001","start_time":"2026-12-23T11:01:00Z"}""";

    [Fact]
    public void Every_source_has_a_name_to_show()
    {
        _ = new TestApp();

        Assert.All(Enum.GetValues<WorldSource>(), source =>
        {
            var (name, label) = SourcesViewModel.NameOf(source);
            Assert.False(string.IsNullOrEmpty(name) || string.IsNullOrEmpty(label));
        });
    }

    [Fact]
    public void A_source_that_a_web_page_cannot_ask_is_off_and_never_answers()
    {
        var app = new TestApp(platform: new Platform(IsWebPage: true), web: new FakeWeb());
        using var use = app.World.Use(WorldParts.Insurgencies);

        Assert.Equal(SourceState.Off, app.World.StatusOf(WorldSource.Insurgencies).State);
        Assert.True(app.World.WaitsFor(WorldParts.Insurgencies));
        Assert.False(app.World.WaitsFor(WorldParts.Hubs | WorldParts.Kills));
    }

    [Fact]
    public void The_status_bar_shows_the_server_and_the_time_in_EVE()
    {
        var web = new FakeWeb();
        web.Put("/status", Status);
        var app = new TestApp(web: web);
        app.Time.Advance(1);

        Assert.Equal(("Players online: 23,456", "EVE 18:00"), (app.Shell.Sources.Server, app.Shell.Sources.EveTime));
        Assert.Contains("11:01", app.Shell.Sources.ServerHint, StringComparison.Ordinal);
        app.Time.Advance(60);
        Assert.Equal("EVE 18:01", app.Shell.Sources.EveTime);

        web.Put("/status", Status.Replace("}", ",\"vip\":true}", StringComparison.Ordinal));
        app.Time.Advance(30);
        Assert.Equal(Strings.ServerVip, app.Shell.Sources.Server);
    }

    [Fact]
    public void Each_source_has_a_state_of_its_own()
    {
        var web = new FakeWeb();
        web.Put("/status", Status);
        var app = new TestApp(new AppSettings { World = new WorldSettings(Kills: false) }, web: web);
        app.Time.Advance(1);
        Assert.Equal(["EVE data (ESI)", "zKillboard: off", "Wormholes (EVE-Scout): unavailable"], Texts());

        web.Put("/status", """{"error":"Down for maintenance"}""", HttpStatusCode.ServiceUnavailable);
        app.Time.Advance(60);
        Assert.Equal("EVE data (ESI): unavailable", Texts()[0]);
        Assert.Equal(Strings.ServerUnknown, app.Shell.Sources.Server);
        Assert.Contains("Down for maintenance", app.Shell.Sources.Items[0].Hint, StringComparison.Ordinal);

        app.Shell.Sources.Items[0].Open.Execute(null); // for touch, where hovering is not possible
        Assert.Contains("Down for maintenance", app.Shell.Notice, StringComparison.Ordinal);

        web.Put("/status", Status);
        app.Time.Advance(600);
        Assert.Equal("EVE data (ESI)", Texts()[0]);

        string[] Texts() => [.. app.Shell.Sources.Items.Select(item => item.Text)];
    }

    [Fact]
    public void Without_internet_only_the_clock_is_there()
    {
        var app = new TestApp();
        app.Time.Advance(1);
        Assert.Empty(app.Shell.Sources.Items);
        Assert.Null(app.Shell.Sources.Server);
        Assert.Equal("EVE 18:00", app.Shell.Sources.EveTime);
    }

    [Fact]
    public void A_part_is_asked_for_only_while_something_uses_it()
    {
        var web = new FakeWeb();
        web.Put("/incursions", "[]");
        var app = new TestApp(web: web);
        app.Time.Advance(600);
        Assert.Equal(0, web.Count("/incursions"));

        var one = app.World.Use(WorldParts.Incursions);
        var two = app.World.Use(WorldParts.Incursions | WorldParts.Server);
        app.Time.Advance(1);
        Assert.Equal(1, web.Count("/incursions"));
        one.Dispose();
        one.Dispose(); // disposing twice does no harm
        app.Time.Advance(600);
        int asked = web.Count("/incursions");
        Assert.True(asked > 1);
        two.Dispose();
        app.Time.Advance(600);
        Assert.Equal(asked, web.Count("/incursions"));
    }

    [Fact]
    public void Names_and_kills_survive_a_restart()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"smtx-test-{Guid.NewGuid():N}");
        try
        {
            var (web, time) = (new FakeWeb(), new ManualTime());
            web.Put("sequence.json", """{"sequence":7}""");
            web.Put("/7.json", """
                {"killmail_id":70,"hash":"0","esi":{"killmail_time":"2026-12-23T17:58:00Z","solar_system_id":30000142,"attackers":[{"character_id":90000002,"final_blow":true,"ship_type_id":587}],
                  "victim":{"character_id":90000001,"ship_type_id":670}},"zkb":{"totalValue":5,"npc":false},"uploaded_at":1798048700}
                """);
            web.Put("/universe/names", """[{"id":90000001,"name":"Example Pilot","category":"character"}]""");
            using (var world = Make())
            {
                using var use = world.Use(WorldParts.Kills);
                Assert.Null(world.NameOf(90000001));
                time.Advance(1);
                Assert.Equal("Example Pilot", world.NameOf(90000001));
            }

            web.Requests.Clear();
            using (var world = Make())
            {
                using var use = world.Use(WorldParts.Kills);
                time.Advance(1);
                Assert.Equal("Example Pilot", world.NameOf(90000001));
                var kill = Assert.Single(world.Kills);
                Assert.Equal((70, true, 90000002), (kill.Id, kill.IsPod, kill.Pilots[0].Value));
                Assert.Equal(["https://r2z2.zkillboard.com/ephemeral/8.json"], web.Requests.Select(request => request.Address));
            }

            WorldData Make() => new(ShippedMap.Load(), ShippedMap.LoadShips(), ShippedMap.LoadImplants(), new SettingsService(null, time), time, run => run(), new HttpMessageInvoker(web), "1.2.3", folder);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
