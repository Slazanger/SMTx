namespace SMTx.Build;

internal static class Commands
{
    private const string Solution = "SMTx.slnx";
    private const string DesktopProject = "src/SMTx.Desktop/SMTx.Desktop.csproj";
    private static readonly string[] DesktopSystems = ["win-x64", "linux-x64", "osx-x64", "osx-arm64"];

    public static void Test(Repository repo)
    {
        // Locked: a package version that is not in the lock files fails here instead of changing them.
        repo.DotNet("restore", Solution, "--locked-mode");
        repo.DotNet("build", Solution, "--no-restore", "--configuration", "Release");
        repo.DotNet("test", "--solution", Solution, "--no-build", "--configuration", "Release");
    }

    public static void Data(Repository repo, bool update) =>
        repo.DotNet(["run", "--project", "tools/SMTx.DataGen", "--configuration", "Release", .. update ? ["--", "--update"] : Array.Empty<string>()]);

    /// <param name="test">For trying updates without a release: another version, and a folder to look for updates in. Null for a real package.</param>
    public static void Package(Repository repo, string rid, (string Version, string Feed)? test)
    {
        if (!DesktopSystems.Contains(rid))
        {
            throw new BuildException($"\"{rid}\" is not a system we package for. Use one of: {string.Join(", ", DesktopSystems)}");
        }

        if (rid.StartsWith("osx-", StringComparison.Ordinal) && !OperatingSystem.IsMacOS())
        {
            throw new BuildException("macOS packages can only be made on a Mac (decision 0005). Use the Package workflow on GitHub.");
        }

        // First, so that a mistake there shows before a long build.
        using var certificates = rid.StartsWith("osx-", StringComparison.Ordinal) ? MacCertificates.Install(repo, Environment.GetEnvironmentVariable) : null;
        var signing = Signing.From(rid, certificates?.Over(Environment.GetEnvironmentVariable) ?? Environment.GetEnvironmentVariable);

        string version = test?.Version ?? repo.GetVersion();
        string app = Empty("publish"), output = Empty("vpk");

        // As a property: --runtime would replace the list of systems that the lock files were made for.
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

        string Empty(string kind)
        {
            string folder = Path.Combine(repo.Artifacts, kind, rid);
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            return folder;
        }
    }

    /// <summary>Puts the packages of every system into a draft release on GitHub, which nobody else sees until a person publishes it.</summary>
    /// <param name="folder">Holds what "package" made for each system.</param>
    /// <param name="checkOnly">Only look whether everything is there.</param>
    public static void Release(Repository repo, string folder, bool checkOnly)
    {
        string version = repo.GetVersion();
        if (!checkOnly && !Packages.IsRelease(version))
        {
            throw new BuildException("A release needs a commit with a tag such as v1.2.3, and no changes.");
        }

        var files = Packages.CheckRelease(folder, version, DesktopSystems);
        string sums = Path.Combine(folder, "SHA256SUMS.txt");
        File.WriteAllText(sums, Packages.Checksums(folder, files));
        Console.WriteLine($"{files.Count} files of version {version} are complete.");
        if (checkOnly)
        {
            return;
        }

        repo.Run("gh", ["release", "create", $"v{version}", "--draft", "--verify-tag", "--title", $"SMTx {version}", "--notes-file", Path.Combine(repo.Root, "docs", "release-notes.md"),
            .. version.Contains('-', StringComparison.Ordinal) ? ["--prerelease"] : Array.Empty<string>(),
            .. files.Select(name => Path.Combine(folder, name)), sums]);
    }
}
