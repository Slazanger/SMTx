using System.IO.Compression;
using System.Security.Cryptography;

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

    /// <param name="site">A folder that does not exist yet.</param>
    public static void Unpack(string file, string site)
    {
        ZipFile.ExtractToDirectory(file, site);
        if (!File.Exists(Path.Combine(site, "index.html")))
        {
            throw new BuildException($"There is no website in {file}.");
        }
    }
}
