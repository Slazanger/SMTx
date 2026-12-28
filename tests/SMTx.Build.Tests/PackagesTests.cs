using System.Security.Cryptography;

namespace SMTx.Build.Tests;

public sealed class PackagesTests : IDisposable
{
    [Theory]
    [InlineData("1.0.0", false)]
    [InlineData("1.0.0-beta.1", true)]
    public void A_release_is_a_draft_for_a_tag_that_exists(string version, bool forTesting)
    {
        string[] arguments = Packages.ReleaseArguments(version, "notes.md", ["a.zip"]);
        Assert.Equal(["release", "create", "v" + version, "--repo", "Slazanger/SMTx", "--draft", "--verify-tag"], arguments[..7]);
        Assert.Equal(forTesting, arguments.Contains("--prerelease"));
        Assert.Equal("a.zip", arguments[^1]);
    }

    [Theory]
    [InlineData("0.0.1-dev.gabc123", false)]
    [InlineData("0.0.1-dev.gabc123.modified", false)]
    [InlineData("1.0.0", true)]
    [InlineData("1.0.0-beta.1", true)]
    public void Only_a_tag_makes_a_release(string version, bool isRelease) => Assert.Equal(isRelease, Packages.IsRelease(version));

    private static readonly string[] Rids = ["win-x64", "linux-x64"];

    private readonly string _folder = Directory.CreateTempSubdirectory("smtx-packages-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("Slazanger.SMTx-win-x64-Setup.exe", "win-x64", "SMTx-1.2.3-win-x64-setup-unsigned.exe")]
    [InlineData("Slazanger.SMTx-win-x64-Portable.zip", "win-x64", "SMTx-1.2.3-win-x64-portable-unsigned.zip")]
    [InlineData("Slazanger.SMTx-osx-arm64-Setup.pkg", "osx-arm64", "SMTx-1.2.3-osx-arm64-setup-unsigned.pkg")]
    [InlineData("Slazanger.SMTx-linux-x64.AppImage", "linux-x64", "SMTx-1.2.3-linux-x64-unsigned.AppImage")]
    [InlineData("Slazanger.SMTx-1.2.3-win-x64-full.nupkg", "win-x64", "Slazanger.SMTx-1.2.3-win-x64-full.nupkg")]
    [InlineData("releases.win-x64.json", "win-x64", "releases.win-x64.json")]
    [InlineData("assets.win-x64.json", "win-x64", null)]
    [InlineData("RELEASES-win-x64", "win-x64", null)]
    public void Files_for_people_get_clear_names_and_those_for_the_app_keep_theirs(string file, string rid, string? expected) =>
        Assert.Equal(expected, Packages.NameOf(file, rid, "1.2.3", "-unsigned"));

    [Theory]
    [InlineData("win-x64", "[win]", "SMTx.Desktop.exe", "smtx.ico")]
    [InlineData("linux-x64", "[linux]", "SMTx.Desktop", "smtx.png")]
    [InlineData("osx-arm64", "[osx]", "SMTx.Desktop", "smtx.icns")]
    public void Each_system_has_its_own_channel_and_an_icon_that_is_there(string rid, string directive, string program, string icon)
    {
        string root = Repository.Find().Root;
        string[] arguments = Packages.Arguments(root, rid, "1.2.3", "app", "out");
        Assert.Equal(directive, arguments[1]);
        Assert.Equal(rid, After("--channel"));
        Assert.Equal(program, After("--mainExe"));
        Assert.Equal(icon, Path.GetFileName(After("--icon")));
        Assert.True(File.Exists(After("--icon")));

        string After(string option) => arguments[Array.IndexOf(arguments, option) + 1];
    }

    [Fact]
    public void An_installed_app_and_its_settings_never_share_a_folder() =>
        Assert.NotEqual("SMTx", Packages.Id); // removing the app deletes the folder with this name

    [Fact]
    public void A_complete_release_passes()
    {
        Fill();
        var files = Packages.CheckRelease(_folder, "1.2.3", Rids);
        Assert.Equal(8, files.Count);

        string[] sums = Packages.Checksums(_folder, files).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(8, sums.Length);
        Assert.All(sums, line => Assert.Matches("^[0-9a-f]{64}  [^ ]+$", line));
    }

    [Theory]
    [InlineData("releases.linux-x64.json", "linux-x64 are missing")]
    [InlineData("SMTx-1.2.3-browser.zip", "website is missing")]
    [InlineData("SMTx-1.2.3-android-arm64.apk", "Android app is missing")]
    [InlineData("SMTx-1.2.3-linux-x64.AppImage", "nothing of version 1.2.3")]
    [InlineData("Slazanger.SMTx-1.2.3-win-x64-full.nupkg", "has to hold every file")]
    public void A_release_without_one_of_its_files_is_refused(string missing, string reason)
    {
        Fill();
        File.Delete(Path.Combine(_folder, missing));
        Refused(reason);
    }

    [Fact]
    public void A_release_never_holds_an_Android_app_with_a_test_key()
    {
        Fill();
        File.WriteAllText(Path.Combine(_folder, "SMTx-1.2.3-android-arm64-test-key.apk"), "phone");
        Refused("must not be published");
    }

    [Fact]
    public void A_changed_file_or_another_version_is_refused()
    {
        Fill();
        File.AppendAllText(Path.Combine(_folder, "Slazanger.SMTx-1.2.3-win-x64-full.nupkg"), "x");
        Refused("is not the file");

        Fill(feedVersion: "1.2.4");
        Refused("of version 1.2.4");
    }

    [Fact]
    public void What_vpk_left_out_is_noticed()
    {
        File.WriteAllText(Path.Combine(_folder, "releases.win-x64.json"), "{}");
        Assert.Throws<BuildException>(() => Packages.Collect(_folder, Path.Combine(_folder, "out"), "win-x64", "1.2.3", ""));
    }

    private void Refused(string reason) =>
        Assert.Contains(reason, Assert.Throws<BuildException>(() => Packages.CheckRelease(_folder, "1.2.3", Rids)).Message, StringComparison.Ordinal);

    private void Fill(string feedVersion = "1.2.3")
    {
        File.WriteAllText(Path.Combine(_folder, BrowserPackage.NameOf("1.2.3")), "website");
        File.WriteAllText(Path.Combine(_folder, "SMTx-1.2.3-android-arm64.apk"), "phone");
        foreach (string rid in Rids)
        {
            string name = $"Slazanger.SMTx-1.2.3-{rid}-full.nupkg";
            File.WriteAllText(Path.Combine(_folder, name), rid);
            File.WriteAllText(Path.Combine(_folder, $"SMTx-1.2.3-{rid}{(rid == "win-x64" ? "-setup.exe" : ".AppImage")}"), rid);
            string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(_folder, name))));
            File.WriteAllText(Path.Combine(_folder, $"releases.{rid}.json"), $$"""{"Assets":[{"PackageId":"Slazanger.SMTx","Version":"{{feedVersion}}","Type":"Full","FileName":"{{name}}","SHA256":"{{hash}}"}]}""");
        }
    }
}
