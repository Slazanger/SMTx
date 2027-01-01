using SMTx.App.About;

namespace SMTx.Build;

internal static class Commands
{
    private const string Solution = "SMTx.slnx";

    /// <summary>Everything except the Android app. "dotnet test" would look for a phone to run it on, even though it contains no tests.</summary>
    private const string WithoutAndroid = "SMTx.Desktop.slnf";

    private const string DesktopProject = "src/SMTx.Desktop/SMTx.Desktop.csproj";
    private static readonly string[] DesktopSystems = ["win-x64", "linux-x64", "osx-arm64"];

    /// <summary>The systems that a release must include. macOS is left out for now, because GitHub has no free Macs (docs/releasing.md).</summary>
    private static readonly string[] ReleasedSystems = ["win-x64", "linux-x64"];

    public static void Test(Repository repo)
    {
        // Locked: a package version that is not in the lock files fails here instead of changing them.
        repo.DotNet("restore", Solution, "--locked-mode");
        // Android code is only compiled for real processors when packaging. Here it would take minutes and find nothing.
        repo.DotNet("build", Solution, "--no-restore", "--configuration", "Release", "-p:RunAOTCompilation=false");
        repo.DotNet("test", "--solution", WithoutAndroid, "--no-build", "--configuration", "Release");
    }

    public static void Data(Repository repo, bool update) =>
        repo.DotNet(["run", "--project", "tools/SMTx.DataGen", "--configuration", "Release", .. update ? ["--", "--update"] : Array.Empty<string>()]);

    /// <param name="test">For trying updates without a release: another version, and a folder to look for updates in. Null for a real package.</param>
    public static void Package(Repository repo, string rid, (string Version, string Feed)? test)
    {
        if (AndroidPackage.Systems.Contains(rid) && test is null)
        {
            PackageAndroid(repo, rid);
            return;
        }

        if (rid == BrowserPackage.Rid && test is null)
        {
            PackageBrowser(repo);
            return;
        }

        if (!DesktopSystems.Contains(rid))
        {
            throw new BuildException($"\"{rid}\" is not a system we package for. Use one of: {string.Join(", ", DesktopSystems)}, or without --test {string.Join(", ", AndroidPackage.Systems)}, {BrowserPackage.Rid}");
        }

        if (rid.StartsWith("osx-", StringComparison.Ordinal) && !OperatingSystem.IsMacOS())
        {
            throw new BuildException("macOS packages can only be made on a Mac (decision 0005). Use the Package workflow on GitHub.");
        }

        // Done first, so that a mistake here shows up before a long build.
        using var certificates = rid.StartsWith("osx-", StringComparison.Ordinal) ? MacCertificates.Install(repo, Environment.GetEnvironmentVariable) : null;
        var signing = Signing.From(rid, certificates?.Over(Environment.GetEnvironmentVariable) ?? Environment.GetEnvironmentVariable);

        string version = test?.Version ?? repo.GetVersion();
        string app = Empty("publish"), output = Empty("vpk");

        // Passed as a property: --runtime would replace the list of systems that the lock files were made for.
        repo.DotNet("restore", DesktopProject, "--locked-mode", $"-p:RuntimeIdentifier={rid}", "-p:SelfContained=true");
        repo.DotNet(["publish", DesktopProject, "--no-restore", "--configuration", "Release", "--runtime", rid,
            "--self-contained", "true", "--output", app, $"-p:Version={version}", "-p:DebugType=none",
            .. Packages.IsRelease(version) && test is null ? ["-p:EveClientIdNeeded=true"] : Array.Empty<string>(),
            .. test is { } feed ? [$"-p:UpdateFeed={Path.GetFullPath(feed.Feed)}"] : Array.Empty<string>()]);
        NoticeFiles.Add(repo.Root, app);

        repo.DotNet("tool", "restore");
        repo.Run("dotnet", Packages.Arguments(repo.Root, rid, version, app, output), signing?.ForVpk);

        string packages = Path.Combine(repo.Artifacts, "packages");
        var names = Packages.Collect(output, packages, rid, version, (test is null ? "" : "-test") + Signing.Suffix(rid, signing));
        File.WriteAllText(Path.Combine(packages, $"SHA256SUMS-{rid}.txt"), Packages.Checksums(packages, names));
        Console.WriteLine(signing is null ? "Not signed." : $"Signed, as {string.Join(", ", signing.ForVpk.Keys)} say.");
        Console.WriteLine($"In {packages}:");
        foreach (string name in names)
        {
            Console.WriteLine($"  {name}  {new FileInfo(Path.Combine(packages, name)).Length / 1048576.0:0.0} MB");
        }

        string Empty(string kind) => EmptyFolder(repo, kind, rid);
    }

    /// <summary>Needs the Android workload: "dotnet workload install android".</summary>
    private static void PackageAndroid(Repository repo, string rid)
    {
        // Done first, so that a mistake here shows up before a long build.
        string version = repo.GetVersion();
        using var keys = AndroidKeys.Install(Environment.GetEnvironmentVariable);
        string[] signing = AndroidPackage.SigningArguments(version, keys?.Over(Environment.GetEnvironmentVariable) ?? Environment.GetEnvironmentVariable);

        string output = EmptyFolder(repo, "publish", rid);
        NoticeFiles.CheckLocked(repo.Root, "SMTx.Android");
        repo.DotNet("restore", AndroidPackage.Project, "--locked-mode");
        repo.DotNet(["publish", AndroidPackage.Project, "--no-restore", "--configuration", "Release", "--output", output, $"-p:AndroidSystem={rid}", $"-p:Version={version}",
            $"-p:ApplicationVersion={AndroidPackage.NumberOf(version)}", .. Packages.IsRelease(version) ? ["-p:EveClientIdNeeded=true"] : Array.Empty<string>(), .. signing]);

        string[] made = Directory.GetFiles(output, "*-Signed.apk");
        if (made is not [string file])
        {
            throw new BuildException($"There should be one signed package in {output}, but there are {made.Length}.");
        }

        string packages = Path.Combine(repo.Artifacts, "packages"), name = AndroidPackage.NameOf(rid, version, signing.Length > 0);
        Directory.CreateDirectory(packages);
        File.Copy(file, Path.Combine(packages, name), overwrite: true);
        File.WriteAllText(Path.Combine(packages, $"SHA256SUMS-{rid}.txt"), Packages.Checksums(packages, [name]));
        Console.WriteLine(signing.Length > 0 ? "Signed with the key for releases." : "Signed with the test key of this computer. A package from another computer cannot replace it.");
        Console.WriteLine($"In {packages}:\n  {name}  {new FileInfo(file).Length / 1048576.0:0.0} MB");
    }

    /// <summary>Needs the browser workload: "dotnet workload install wasm-tools-net10".</summary>
    private static void PackageBrowser(Repository repo)
    {
        string version = repo.GetVersion(), output = EmptyFolder(repo, "publish", BrowserPackage.Rid);
        NoticeFiles.CheckLocked(repo.Root, "SMTx.Browser");
        repo.DotNet("restore", BrowserPackage.Project, "--locked-mode");
        repo.DotNet(["publish", BrowserPackage.Project, "--no-restore", "--configuration", "Release", "--output", output, $"-p:Version={version}", "-p:DebugType=none",
            .. Packages.IsRelease(version) ? ["-p:EveClientIdNeeded=true"] : Array.Empty<string>()]);

        string packages = Path.Combine(repo.Artifacts, "packages"), name = BrowserPackage.NameOf(version), file = Path.Combine(packages, name);
        Directory.CreateDirectory(packages);
        BrowserPackage.Pack(Path.Combine(output, "wwwroot"), file);
        File.WriteAllText(Path.Combine(packages, $"SHA256SUMS-{BrowserPackage.Rid}.txt"), Packages.Checksums(packages, [name]));
        Console.WriteLine($"In {packages}:\n  {name}  {new FileInfo(file).Length / 1048576.0:0.0} MB");
    }

    private static string EmptyFolder(Repository repo, string kind, string rid)
    {
        string folder = Path.Combine(repo.Artifacts, kind, rid);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        return folder;
    }

    /// <summary>Puts the packages for every system into a draft release, which players do not see until a person publishes it.</summary>
    /// <param name="folder">Contains the output of "package" for each system.</param>
    /// <param name="checkOnly">Only check whether everything is there.</param>
    public static void Release(Repository repo, string folder, bool checkOnly)
    {
        string version = repo.GetVersion();
        if (!checkOnly && !Packages.IsRelease(version))
        {
            throw new BuildException("A release needs a commit with a tag such as v1.2.3, and no changes.");
        }

        var files = Packages.CheckRelease(folder, version, ReleasedSystems);
        string sums = Path.Combine(folder, "SHA256SUMS.txt");
        File.WriteAllText(sums, Packages.Checksums(folder, files));
        Console.WriteLine($"{files.Count} files of version {version} are complete.");
        if (checkOnly)
        {
            return;
        }

        repo.Run("gh", Packages.ReleaseArguments(version, Path.Combine(repo.Root, "docs", "release-notes.md"), [.. files.Select(name => Path.Combine(folder, name)), sums]));
    }

    /// <summary>Gets the website of a release that a person has published, ready for GitHub Pages. The files come from the release and are not built again.</summary>
    /// <param name="version">For example 1.2.3, with or without the v of its tag.</param>
    public static void Site(Repository repo, string version)
    {
        string tag = version.StartsWith('v') ? version : $"v{version}";
        if (!Repository.IsReleaseTag(tag))
        {
            throw new BuildException($"\"{version}\" is not a version such as 1.2.3 or 1.0.0-beta.1.");
        }

        // Anyone with write access to the repository can see drafts too.
        if (repo.Read("gh", "release", "view", tag, "--repo", PublicSite.Repository, "--json", "isDraft", "--jq", ".isDraft") != "false")
        {
            throw new BuildException($"{tag} is still a draft. Publish it first.");
        }

        string folder = EmptyFolder(repo, "site", "download"), site = EmptyFolder(repo, "site", "wwwroot");
        string name = BrowserPackage.NameOf(tag[1..]), file = Path.Combine(folder, name), sums = Path.Combine(folder, "SHA256SUMS.txt");
        repo.Run("gh", ["release", "download", tag, "--repo", PublicSite.Repository, "--dir", folder, "--pattern", name, "--pattern", "SHA256SUMS.txt"]);
        if (!File.Exists(file) || !File.Exists(sums))
        {
            throw new BuildException($"The release {tag} has no {name} or no SHA256SUMS.txt.");
        }

        BrowserPackage.CheckSum(file, File.ReadAllText(sums));
        BrowserPackage.Unpack(file, site);
        Console.WriteLine($"The website of {tag} is in {site}.");
    }
}
