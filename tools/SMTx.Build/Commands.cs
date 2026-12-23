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

    public static void Package(Repository repo, string rid)
    {
        if (!DesktopSystems.Contains(rid))
        {
            throw new BuildException($"\"{rid}\" is not a system we package for. Use one of: {string.Join(", ", DesktopSystems)}");
        }

        if (rid.StartsWith("osx-", StringComparison.Ordinal) && !OperatingSystem.IsMacOS())
        {
            throw new BuildException("macOS packages can only be made on a Mac (decision 0005). Use the Package workflow on GitHub.");
        }

        string version = repo.GetVersion();
        string publishFolder = Path.Combine(repo.Artifacts, "publish", rid);
        if (Directory.Exists(publishFolder))
        {
            Directory.Delete(publishFolder, recursive: true);
        }

        // As a property: --runtime would replace the list of systems that the lock files were made for.
        repo.DotNet("restore", DesktopProject, "--locked-mode", $"-p:RuntimeIdentifier={rid}", "-p:SelfContained=true");
        repo.DotNet("publish", DesktopProject, "--no-restore", "--configuration", "Release", "--runtime", rid,
            "--self-contained", "true", "--output", publishFolder, $"-p:Version={version}", "-p:DebugType=none");

        // Nothing is signed until phase 7, so every package says so in its name.
        string package = PackageArchive.Create(publishFolder, Path.Combine(repo.Artifacts, "packages"), $"SMTx-{version}-{rid}-unsigned", rid);
        Console.WriteLine($"Package:  {package}");
        Console.WriteLine($"Checksum: {PackageArchive.WriteChecksum(package)}");
    }
}
