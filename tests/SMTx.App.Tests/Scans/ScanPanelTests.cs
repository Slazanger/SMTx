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
    private readonly string _folder = Directory.CreateTempSubdirectory("smtx-scans").FullName;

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
        Assert.Equal(("Tama", "Signatures pasted: 2, new: 2"), (panel.Title, panel.News));
        Assert.Equal([("AAA-111 · Wormhole", "Unstable Wormhole"), ("BBB-222 · Unknown", "")], panel.Items.Select(item => (item.Title, item.Text)));

        app.Time.Advance(600);
        Paste(app, "BBB-222\tCosmic Signature\tGas Site\tVital Core\t100.0%\t1 AU");
        Assert.Equal(["10 min ago · not in the latest list", "10 min ago"], panel.Items.Select(item => item.Side));
        panel.CopyCommand.Execute(null);
        Assert.StartsWith("AAA-111\tCosmic Signature\tWormhole\t", app.Services.Copied, StringComparison.Ordinal);

        // Anomalies alone do not count as a new list, and any other text changes nothing.
        Paste(app, "CCC-333\tCosmic Anomaly\tCombat Site\tDrone Cluster\t100.0%\t1.00 AU");
        Assert.Equal((Strings.PasteOnlyAnomalies, 2), (panel.News, panel.Items.Count));
        Paste(app, "something else");
        Assert.Equal((Strings.PasteUnknown, 2), (panel.News, panel.Items.Count));

        Assert.Contains(app.Panel<DetailsViewModel>("details").News.All, fact => fact.Value == "Signatures: 2, wormholes: 1");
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
        Assert.Equal($"{FakeLogs.Pilot} in Jita", panel.Elsewhere);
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
