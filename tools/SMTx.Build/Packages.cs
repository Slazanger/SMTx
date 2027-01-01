using System.Security.Cryptography;
using System.Text.Json;
using SMTx.App.About;

namespace SMTx.Build;

/// <summary>Builds installers and update files with vpk, Velopack's tool (decision 0013).</summary>
internal static class Packages
{
    /// <summary>Never change this: it is how an installed app recognises its updates. On Windows it is also the name of the app's folder, which is deleted when the app
    /// is removed,
    /// so nothing else may ever use that name.</summary>
    public const string Id = "Slazanger.SMTx";

    /// <summary>The start of the version for a commit without a tag. Lower than every release, but not 0.0.0, which vpk refuses.</summary>
    public const string DevelopmentVersion = "0.0.1-dev";

    private const string Executable = "SMTx.Desktop";

    /// <summary>The arguments for vpk. Each system has its own channel, so that no app is offered files for another system.</summary>
    /// <param name="app">The folder with the published app.</param>
    /// <param name="output">An empty folder.</param>
    public static string[] Arguments(string root, string rid, string version, string app, string output)
    {
        string system = rid.Split('-')[0];
        string assets = Path.Combine(root, "src", "SMTx.Desktop", "Assets");
        return
        [
            "vpk", $"[{system}]", "pack", "--skip-updates", "--yes",
            "--packId", Id, "--packTitle", "SMTx", "--packAuthors", "Slazanger", "--packVersion", version,
            "--packDir", app, "--mainExe", system == "win" ? Executable + ".exe" : Executable,
            "--runtime", rid, "--channel", rid, "--outputDir", output, "--delta", "None",
            "--icon", Path.Combine(assets, system switch { "win" => "smtx.ico", "osx" => "smtx.icns", _ => "smtx.png" }),
            .. system switch
            {
                "linux" => ["--categories", "Game"],
                "osx" => ["--bundleId", "io.github.slazanger.smtx"],
                _ => Array.Empty<string>(),
            },
        ];
    }

    /// <summary>Gives clear names to the files that people download. Files that only the app reads keep their names, because its list of versions refers to them.</summary>
    /// <returns>The names of all files.</returns>
    public static IReadOnlyList<string> Collect(string output, string packages, string rid, string version, string suffix)
    {
        Directory.CreateDirectory(packages);
        var names = new List<string>();
        foreach (string file in Directory.EnumerateFiles(output).Order(StringComparer.Ordinal))
        {
            if (NameOf(Path.GetFileName(file), rid, version, suffix) is { } name)
            {
                File.Copy(file, Path.Combine(packages, name), overwrite: true);
                names.Add(name);
            }
        }

        if (!names.Contains(FeedOf(rid)) || !names.Any(name => name.EndsWith(".nupkg", StringComparison.Ordinal)) || !names.Any(name => name.StartsWith("SMTx-", StringComparison.Ordinal)))
        {
            throw new BuildException($"vpk did not make everything. There is only: {string.Join(", ", names)}");
        }

        return names;
    }

    /// <summary>Whether the version comes from a tag rather than a commit in between.</summary>
    public static bool IsRelease(string version) => !version.StartsWith(DevelopmentVersion, StringComparison.Ordinal);

    /// <summary>The list of versions for one system, which the app requests.</summary>
    public static string FeedOf(string rid) => $"releases.{rid}.json";

    /// <summary>Null for files that nobody needs.</summary>
    internal static string? NameOf(string file, string rid, string version, string suffix) => file switch
    {
        _ when file.EndsWith("-Setup.exe", StringComparison.Ordinal) => $"SMTx-{version}-{rid}-setup{suffix}.exe",
        _ when file.EndsWith("-Setup.pkg", StringComparison.Ordinal) => $"SMTx-{version}-{rid}-setup{suffix}.pkg",
        _ when file.EndsWith("-Portable.zip", StringComparison.Ordinal) => $"SMTx-{version}-{rid}-portable{suffix}.zip",
        _ when file.EndsWith(".AppImage", StringComparison.Ordinal) => $"SMTx-{version}-{rid}{suffix}.AppImage",
        _ when file.EndsWith("-full.nupkg", StringComparison.Ordinal) || file == FeedOf(rid) => file,
        _ => null, // lists for uploading with vpk, and for apps that still use Squirrel
    };

    /// <summary>One line for each file, in the format that <c>sha256sum --check</c> and <c>shasum -a 256 --check</c> read.</summary>
    public static string Checksums(string folder, IEnumerable<string> names) => string.Concat(names.Order(StringComparer.Ordinal).Select(name =>
    {
        using var stream = File.OpenRead(Path.Combine(folder, name));
        return $"{Convert.ToHexStringLower(SHA256.HashData(stream))}  {name}\n";
    }));

    /// <summary>The arguments that tell gh to create a draft release for a tag that is already on GitHub.</summary>
    /// <param name="files">Including their folders.</param>
    public static string[] ReleaseArguments(string version, string notes, IEnumerable<string> files) =>
    [
        "release", "create", $"v{version}", "--repo", PublicSite.Repository, "--draft", "--verify-tag", "--title", $"SMTx {version}", "--notes-file", notes,
        .. version.Contains('-', StringComparison.Ordinal) ? ["--prerelease"] : Array.Empty<string>(),
        .. files,
    ];

    /// <summary>Checks that a release has the website, the Android app signed with our key and everything for every desktop system, all of the same version, and that
    /// each list of versions matches its files.</summary>
    /// <returns>The files to publish.</returns>
    public static IReadOnlyList<string> CheckRelease(string folder, string version, IReadOnlyList<string> rids)
    {
        var files = Directory.EnumerateFiles(folder).Select(file => Path.GetFileName(file)).Where(name => !name.StartsWith("SHA256SUMS", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList();
        if (!files.Contains(BrowserPackage.NameOf(version)))
        {
            throw new BuildException($"There is no {BrowserPackage.NameOf(version)} in {folder}, so the website is missing.");
        }

        if (AndroidPackage.NameOf(AndroidPackage.Phones, version, signed: true) is var android && !files.Contains(android))
        {
            throw new BuildException($"There is no {android} in {folder}, so the Android app is missing or not signed with our key.");
        }

        if (files.Find(name => name.EndsWith($"{AndroidPackage.TestKeySuffix}.apk", StringComparison.Ordinal)) is { } test)
        {
            throw new BuildException($"{test} is not signed with our key, so it must not be published.");
        }

        foreach (string rid in rids)
        {
            if (!files.Contains(FeedOf(rid)))
            {
                throw new BuildException($"There is no {FeedOf(rid)} in {folder}, so the packages for {rid} are missing.");
            }

            if (!files.Any(name => name.StartsWith($"SMTx-{version}-{rid}", StringComparison.Ordinal)))
            {
                throw new BuildException($"There is nothing of version {version} to download for {rid}.");
            }

            using var feed = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, FeedOf(rid))));
            var assets = feed.RootElement.GetProperty("Assets").EnumerateArray().ToList();
            foreach (var asset in assets)
            {
                string name = asset.GetProperty("FileName").GetString()!, found = asset.GetProperty("Version").GetString()!;
                if (found != version || !files.Contains(name))
                {
                    throw new BuildException($"{FeedOf(rid)} lists {name} of version {found}, but this is {version} and has to hold every file.");
                }

                using var stream = File.OpenRead(Path.Combine(folder, name));
                if (!string.Equals(Convert.ToHexString(SHA256.HashData(stream)), asset.GetProperty("SHA256").GetString(), StringComparison.OrdinalIgnoreCase))
                {
                    throw new BuildException($"{name} is not the file that {FeedOf(rid)} was made for.");
                }
            }

            if (assets.Count == 0)
            {
                throw new BuildException($"{FeedOf(rid)} is empty.");
            }
        }

        return files;
    }
}
