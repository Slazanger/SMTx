using SMTx.App.Scans;
using SMTx.App.Tests.World;
using SMTx.App.World;
using SMTx.Core.Scans;
using SMTx.Core.Sovereignty;

namespace SMTx.App.Tests.Scans;

/// <summary>What the player pasted must survive other programs and odd files.</summary>
public sealed class SavedFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("smtx-saved").FullName;

    private string Hubs => Path.Combine(_folder, "hubs.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_file_that_another_program_holds_is_not_written_over()
    {
        new HubBook(_folder).Put([new(FakeNewEden.Jita, [new(1, "Cynosural Suppression", 0, true)])]);
        string before = File.ReadAllText(Hubs);
        HubBook book;
        using (new FileStream(Hubs, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            book = new HubBook(_folder);
        }

        Assert.StartsWith("hubs.json is in use by another program", book.Problem, StringComparison.Ordinal);
        book.Put([new(FakeNewEden.Tama, [new(1, "Cynosural Navigation", 0, true)])]);
        Assert.Equal(before, File.ReadAllText(Hubs));
        Assert.NotNull(book.Problem);
        Assert.Contains(FakeNewEden.Jita, new HubBook(_folder).Systems.Keys);
    }

    [Fact]
    public void Empty_places_in_a_file_are_left_out()
    {
        File.WriteAllText(Path.Combine(_folder, "signatures.json"), """{"version":1,"systems":{"30000142":null,"30000144":{"pasted":"2026-12-23T10:00:00Z","signatures":[null]}}}""");
        File.WriteAllText(Hubs, """{"version":1,"systems":{"30000142":[null],"30000144":null}}""");
        Assert.Empty(new SignatureBook(_folder).Systems);
        Assert.Empty(new HubBook(_folder).Systems);
    }

    [Fact]
    public void Hubs_of_systems_that_are_not_on_the_map_are_not_shown()
    {
        var app = new TestApp();
        app.World.Hubs.Put([new(new(31999999), [new HubUpgrade(1, "Cynosural Suppression", 0, true)])]);
        Assert.Empty(app.Panel<HubsViewModel>("hubs").Items);
    }

    [Fact]
    public void A_list_from_SMT_does_not_take_back_what_is_known()
    {
        var found = SystemSignatures.Empty.With([new("ABC-123", "Wormhole", "")], DateTimeOffset.UnixEpoch);
        var lines = SignatureText.Read("ABC-123\tCosmic Signature\tUnknown\t\t\t", out _);
        Assert.Equal("Wormhole", Assert.Single(found.With(lines, DateTimeOffset.UnixEpoch).Signatures).Type);
    }
}
