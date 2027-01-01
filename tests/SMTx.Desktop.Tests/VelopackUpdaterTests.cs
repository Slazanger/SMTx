using System.Net;
using System.Security.Cryptography;
using SMTx.App.Updates;
using SMTx.Tests.Shared;
using Velopack.Locators;
using Velopack.Sources;

namespace SMTx.Desktop.Tests;

/// <summary>Velopack itself, with a made-up installed app and a made-up feed.</summary>
public sealed class VelopackUpdaterTests : IDisposable
{
    private const string Id = "Test.App", Channel = "test-x64";

    private readonly string _folder = Directory.CreateTempSubdirectory("smtx-update-").FullName;
    private readonly byte[] _package = "Not really a package"u8.ToArray();

    private string Feed => Directory.CreateDirectory(Path.Combine(_folder, "feed")).FullName;

    private string Installed => Directory.CreateDirectory(Path.Combine(_folder, "packages")).FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_copy_that_was_not_installed_has_no_updater() => Assert.Null(VelopackUpdater.Find(null, "1.0.0", [], VelopackLocator.CreateDefaultForPlatform()));

    [Fact]
    public void An_installed_copy_has_one() => Assert.NotNull(VelopackUpdater.Find(null, "1.0.0", [], Locator()));

    [Fact]
    public async Task A_newer_version_is_found_and_fetched()
    {
        Publish("1.1.0");
        var updater = FromFolder();

        var update = await updater.CheckAsync(false, TestContext.Current.CancellationToken);
        Assert.Equal(new AppUpdate("1.1.0"), update);
        Assert.DoesNotContain(Directory.EnumerateFiles(Installed), file => file.EndsWith(".nupkg", StringComparison.Ordinal));

        int last = 0;
        await updater.DownloadAsync(update!, percent => last = percent, TestContext.Current.CancellationToken);
        Assert.Equal(100, last);
        Assert.Equal(_package, File.ReadAllBytes(Path.Combine(Installed, NameOf("1.1.0"))));
    }

    [Theory]
    [InlineData("1.0.0")]
    [InlineData("0.9.0")]
    [InlineData("1.0.0-beta.1")]
    public async Task The_same_or_an_older_version_is_no_update(string version)
    {
        Publish(version);
        Assert.Null(await FromFolder().CheckAsync(true, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_damaged_package_is_refused()
    {
        Publish("1.1.0");
        File.WriteAllText(Path.Combine(Feed, NameOf("1.1.0")), "Something else here.");
        var updater = FromFolder();
        var update = await updater.CheckAsync(false, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<UpdateException>(() => updater.DownloadAsync(update!, _ => { }, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(Path.Combine(Installed, NameOf("1.1.0"))));
    }

    [Fact]
    public async Task A_broken_list_of_versions_is_a_problem_to_tell()
    {
        File.WriteAllText(Path.Combine(Feed, $"releases.{Channel}.json"), "<html>");
        await Assert.ThrowsAsync<UpdateException>(() => FromFolder().CheckAsync(false, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GitHub_is_asked_without_a_token_and_under_the_name_of_the_app()
    {
        using var web = new FakeWeb();
        web.Put("releases?per_page=10&page=1", $$"""
            [{"name":"SMTx 1.2.0-beta.1","prerelease":true,"published_at":"2026-12-24T10:00:00Z","assets":[{{Asset("1.2.0-beta.1")}}]},
             {"name":"SMTx 1.1.0","prerelease":false,"published_at":"2026-12-20T10:00:00Z","assets":[{{Asset("1.1.0")}}]}]
            """);
        web.Put("/v1.2.0-beta.1/list", List("1.2.0-beta.1"));
        web.Put("/v1.1.0/list", List("1.1.0"));
        var updater = new VelopackUpdater(tests => VelopackUpdater.GitHub(tests, new VelopackUpdater.Downloader("1.0.0", web)), [], Locator());

        Assert.Equal("1.1.0", (await updater.CheckAsync(false, TestContext.Current.CancellationToken))!.Version);
        Assert.Equal("1.2.0-beta.1", (await updater.CheckAsync(true, TestContext.Current.CancellationToken))!.Version);

        Assert.StartsWith("https://api.github.com/repos/Slazanger/SMTx/", web.Requests[0].Address, StringComparison.Ordinal);
        Assert.All(web.Requests, request =>
        {
            Assert.Equal("SMTx/1.0.0 (+https://github.com/Slazanger/SMTx)", request.Headers["User-Agent"]);
            Assert.DoesNotContain("Authorization", request.Headers.Keys);
        });

        static string Asset(string version) => $$"""{"name":"releases.{{Channel}}.json","url":"https://api.github.com/v{{version}}/list","browser_download_url":"https://github.com/v{{version}}/list"}""";
    }

    [Fact]
    public async Task Releases_that_nobody_may_read_are_a_problem_to_tell()
    {
        using var web = new FakeWeb();
        web.Put("releases?per_page=10&page=1", "{}", HttpStatusCode.NotFound);
        var updater = new VelopackUpdater(tests => VelopackUpdater.GitHub(tests, new VelopackUpdater.Downloader("1.0.0", web)), [], Locator());

        var error = await Assert.ThrowsAsync<UpdateException>(() => updater.CheckAsync(false, TestContext.Current.CancellationToken));
        Assert.Contains("404", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_what_was_found_can_be_installed() =>
        Assert.Throws<UpdateException>(() => FromFolder().InstallAfterExit(new AppUpdate("6.6.6"), restart: true));

    private static string NameOf(string version) => $"{Id}-{version}-{Channel}-full.nupkg";

    private VelopackUpdater FromFolder() => new(_ => new SimpleFileSource(new DirectoryInfo(Feed)), [], Locator());

    private TestVelopackLocator Locator() => new(Id, "1.0.0", Installed, appDir: null, rootDir: null, updateExe: null, channel: Channel);

    private void Publish(string version)
    {
        File.WriteAllBytes(Path.Combine(Feed, NameOf(version)), _package);
        File.WriteAllText(Path.Combine(Feed, $"releases.{Channel}.json"), List(version));
    }

#pragma warning disable CA5350 // Velopack's lists include it.
    private string List(string version) => $$"""
        {"Assets":[{"PackageId":"{{Id}}","Version":"{{version}}","Type":"Full","FileName":"{{NameOf(version)}}","Size":{{_package.Length}},
        "SHA1":"{{Convert.ToHexString(SHA1.HashData(_package))}}","SHA256":"{{Convert.ToHexString(SHA256.HashData(_package))}}"}]}
        """;
#pragma warning restore CA5350
}
