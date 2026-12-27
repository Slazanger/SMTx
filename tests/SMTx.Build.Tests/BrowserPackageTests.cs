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
}
