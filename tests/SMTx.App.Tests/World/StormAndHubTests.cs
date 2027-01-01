using SMTx.App.Details;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Map;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

public sealed class StormAndHubTests : IDisposable
{
    private readonly FakeWeb _web = FakeNewEden.Make();
    private readonly string _folder = Directory.CreateTempSubdirectory("smtx-hubs").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Storms_are_in_the_background_in_the_list_and_in_the_details()
    {
        _web.Put("/v2/public/observations", """[{"created_at":"2026-12-22T16:00:00.000Z","observation_type":"plasma_a","observation_category":"storm","system_id":30002813}]""");
        var app = new TestApp(web: _web);
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        map.Background = map.BackgroundChoices.Single(choice => choice.Value == BackgroundKind.Storms);
        app.Time.Advance(2);
        Assert.Null(map.Problem);
        var background = map.Navigator.MapValues.Background;
        Assert.True(background.Length > 5);
        Assert.Equal(background.Max(mark => mark.Colour.Alpha), background.Single(mark => mark.System == FakeNewEden.Tama).Colour.Alpha);

        var list = app.Panel<ConflictsViewModel>("conflicts");
        list.Appear(true);
        Assert.Equal(("Tama", "The Citadel", Strings.StormPlasma, "there for 1 d 2 h"), (Assert.Single(list.Storms.Items).Name, list.Storms.Items[0].Region, list.Storms.Items[0].Effect, list.Storms.Items[0].Since));
        app.Navigation.Select(FakeNewEden.Tama);
        Assert.Contains(app.Panel<DetailsViewModel>("details").News.All, fact => fact.Label == Strings.Storm && fact.Value.EndsWith(Strings.StormCenter, StringComparison.Ordinal));

        // Far from any storm, the news can still be read.
        app.Navigation.Select(FakeNewEden.Claimed);
        Assert.DoesNotContain(app.Panel<DetailsViewModel>("details").News.All, fact => fact.Label == Strings.Storm);
    }

    [Fact]
    public void Upgrades_are_pasted_shown_changed_and_kept()
    {
        var app = new TestApp(folder: _folder);
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.Upgrades);
        Assert.Equal(Strings.ValueNoUpgrades, map.Problem);

        app.Services.Clipboard = "Sovereignty Hub 1DQ1-A\r\n1\tCynosural Suppression\tOnline\r\n2\tMinor Threat Detection Array 3\tOnline\r\n3\tCynosural Navigation\tOffline";
        app.Scans.PasteAsync();
        var value = Assert.Single(map.Navigator.MapValues.Values);
        Assert.Equal((FakeNewEden.Claimed, "2", "Cynosural Suppression +1", null), (value.System, value.Text, value.Extra, map.Problem));

        var panel = app.Panel<HubsViewModel>("hubs");
        Assert.Equal(("Upgrades saved, systems: 1", "1DQ1-A", "Delve"), (panel.News, Assert.Single(panel.Items).Title, panel.Items[0].Side));
        app.Navigation.Select(FakeNewEden.Claimed);
        Assert.Contains(app.Panel<DetailsViewModel>("details").News.All, fact => fact.Label == Strings.ValueUpgrades && fact.Value.EndsWith("Cynosural Navigation (offline)", StringComparison.Ordinal));
        Assert.StartsWith("1\tCynosural Suppression\tOnline", panel.Text, StringComparison.Ordinal);
        panel.Text = "what is this";
        panel.SaveCommand.Execute(null);
        Assert.Contains("what is this", panel.News, StringComparison.Ordinal);
        panel.Text = "1 Clone Vat Bay Online";
        panel.SaveCommand.Execute(null);

        var next = new TestApp(folder: _folder);
        Assert.Equal("Clone Vat Bay", Assert.Single(next.World.Hubs.Of(FakeNewEden.Claimed)).Name);
        var later = next.Panel<HubsViewModel>("hubs");
        next.Navigation.Select(FakeNewEden.Claimed);
        later.Text = "";
        later.SaveCommand.Execute(null);
        Assert.True(later.IsEmpty);
    }
}
