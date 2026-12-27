using System.IO.Compression;

namespace SMTx.Build;

/// <summary>Makes the package for browsers: the files of a website, in one archive.</summary>
internal static class BrowserPackage
{
    public const string Project = "src/SMTx.Browser/SMTx.Browser.csproj", Rid = "browser";

    public static string NameOf(string version) => $"SMTx-{version}-{Rid}.zip";

    /// <param name="site">The folder with the website.</param>
    public static void Pack(string site, string file)
    {
        if (!File.Exists(Path.Combine(site, "index.html")))
        {
            throw new BuildException($"There is no website in {site}.");
        }

        File.Delete(file);
        ZipFile.CreateFromDirectory(site, file);
    }
}
