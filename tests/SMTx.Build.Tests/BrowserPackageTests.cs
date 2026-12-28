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
    public void A_new_website_replaces_all_of_the_old_one_and_nothing_else()
    {
        string file = Archive("index.html"), checkout = Checkout();
        BrowserPackage.Replace(file, checkout);

        Assert.Equal(["index.html"], Directory.EnumerateFileSystemEntries(Path.Combine(checkout, "SMTx")).Select(Path.GetFileName));
        Assert.Equal([".git", ".gitattributes", ".nojekyll", "SMTx"], Directory.EnumerateFileSystemEntries(checkout).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void An_archive_without_a_website_leaves_the_old_one_alone()
    {
        string file = Archive("other.txt"), checkout = Checkout();
        Assert.Throws<BuildException>(() => BrowserPackage.Replace(file, checkout));
        Assert.True(File.Exists(Path.Combine(checkout, "SMTx", "old.js")));
        Assert.False(Directory.Exists(Path.Combine(checkout, "SMTx.new")));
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

    [Theory]
    [InlineData(".nojekyll")]
    [InlineData(".gitattributes")]
    public void A_repository_where_the_app_would_not_start_is_refused(string missing)
    {
        string checkout = Checkout();
        BrowserPackage.CheckCheckout(checkout);
        File.Delete(Path.Combine(checkout, missing));
        Assert.Contains(missing, Assert.Throws<BuildException>(() => BrowserPackage.CheckCheckout(checkout)).Message, StringComparison.Ordinal);
    }

    private string Checkout()
    {
        string checkout = Path.Combine(_folder.FullName, "checkout");
        Directory.CreateDirectory(Path.Combine(checkout, ".git"));
        Directory.CreateDirectory(Path.Combine(checkout, "SMTx"));
        File.WriteAllText(Path.Combine(checkout, "SMTx", "old.js"), "old");
        File.WriteAllText(Path.Combine(checkout, ".nojekyll"), "");
        File.WriteAllText(Path.Combine(checkout, ".gitattributes"), "# A remark\n* -text\n");
        return checkout;
    }

    private string Archive(string content)
    {
        string file = Path.Combine(_folder.FullName, BrowserPackage.NameOf("1.2.3"));
        using var archive = ZipFile.Open(file, ZipArchiveMode.Create);
        archive.CreateEntry(content);
        return file;
    }
}
