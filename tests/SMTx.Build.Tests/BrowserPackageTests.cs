using System.IO.Compression;

namespace SMTx.Build.Tests;

public sealed class BrowserPackageTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("smtx-site");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void The_archive_holds_the_site_and_nothing_from_before()
    {
        string site = Path.Combine(_folder.FullName, "wwwroot"), file = Path.Combine(_folder.FullName, BrowserPackage.NameOf("1.2.3"));
        Assert.Throws<BuildException>(() => BrowserPackage.Pack(site, file));

        Directory.CreateDirectory(Path.Combine(site, "_framework"));
        File.WriteAllText(Path.Combine(site, "index.html"), "page");
        File.WriteAllText(Path.Combine(site, "_framework", "app.wasm"), "code");
        File.WriteAllText(file, "old");
        BrowserPackage.Pack(site, file);

        Assert.EndsWith("SMTx-1.2.3-browser.zip", file, StringComparison.Ordinal);
        using var archive = ZipFile.OpenRead(file);
        Assert.Equal(["_framework/app.wasm", "index.html"], archive.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Only_the_file_of_the_release_is_accepted()
    {
        string file = Archive("index.html"), sums = Packages.Checksums(_folder.FullName, [Path.GetFileName(file)]);
        BrowserPackage.CheckSum(file, sums);
        Assert.Throws<BuildException>(() => BrowserPackage.CheckSum(file, ""));

        File.AppendAllText(file, "x");
        Assert.Throws<BuildException>(() => BrowserPackage.CheckSum(file, sums));
    }

    [Fact]
    public void Only_an_archive_with_a_website_is_unpacked()
    {
        string site = Path.Combine(_folder.FullName, "unpacked");
        BrowserPackage.Unpack(Archive("index.html"), site);
        Assert.True(File.Exists(Path.Combine(site, "index.html")));

        File.Delete(Path.Combine(_folder.FullName, BrowserPackage.NameOf("1.2.3")));
        Assert.Throws<BuildException>(() => BrowserPackage.Unpack(Archive("other.txt"), Path.Combine(_folder.FullName, "empty")));
    }

    private string Archive(string content)
    {
        string file = Path.Combine(_folder.FullName, BrowserPackage.NameOf("1.2.3"));
        using var archive = ZipFile.Open(file, ZipArchiveMode.Create);
        archive.CreateEntry(content);
        return file;
    }
}
