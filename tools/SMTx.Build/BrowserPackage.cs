using System.IO.Compression;
using System.Security.Cryptography;

namespace SMTx.Build;

/// <summary>Makes the package for browsers: the files of a website, in one archive.</summary>
internal static class BrowserPackage
{
    public const string Project = "src/SMTx.Browser/SMTx.Browser.csproj", Rid = "browser";

    /// <summary>The folder of the app in the repository with the website, and so the end of its address.</summary>
    public const string SiteFolder = "SMTx";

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

    /// <summary>Makes sure that a downloaded archive is the one that the release was made with.</summary>
    /// <param name="sums">The text of SHA256SUMS.txt.</param>
    public static void CheckSum(string file, string sums)
    {
        string name = Path.GetFileName(file);
        using var stream = File.OpenRead(file);
        string expected = $"{Convert.ToHexStringLower(SHA256.HashData(stream))}  {name}";
        if (!sums.Split('\n', StringSplitOptions.TrimEntries).Contains(expected))
        {
            throw new BuildException($"{name} is not the file that SHA256SUMS.txt lists.");
        }
    }

    /// <summary>Makes sure that a folder is a checkout of the repository with the website, set up so that the app starts there.</summary>
    public static void CheckCheckout(string checkout)
    {
        if (!Path.Exists(Path.Combine(checkout, ".git")))
        {
            throw new BuildException($"{checkout} is not a checkout of the repository with the website.");
        }

        if (!File.Exists(Path.Combine(checkout, ".nojekyll")))
        {
            throw new BuildException($"There is no .nojekyll in {checkout}. Without it GitHub leaves out folders such as _framework.");
        }

        string attributes = Path.Combine(checkout, ".gitattributes");
        if (!File.Exists(attributes) || !File.ReadLines(attributes).Any(line => line.Trim() == "* -text"))
        {
            throw new BuildException($"There is no line \"* -text\" in {attributes}. Without it git may change files, and browsers refuse those.");
        }
    }

    /// <summary>Puts the website in place of the one before. Nothing of that stays.</summary>
    public static void Replace(string file, string checkout)
    {
        // Unpacked beside it first, so that a broken archive leaves the old website alone.
        string site = Path.Combine(checkout, SiteFolder), unpacked = Path.Combine(checkout, SiteFolder + ".new");
        if (Directory.Exists(unpacked))
        {
            Directory.Delete(unpacked, recursive: true);
        }

        ZipFile.ExtractToDirectory(file, unpacked);
        if (!File.Exists(Path.Combine(unpacked, "index.html")))
        {
            Directory.Delete(unpacked, recursive: true);
            throw new BuildException($"There is no website in {file}.");
        }

        if (Directory.Exists(site))
        {
            Directory.Delete(site, recursive: true);
        }

        Directory.Move(unpacked, site);
    }
}
