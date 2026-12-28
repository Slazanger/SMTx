using SMTx.Build;

const string Usage = """
    Usage: dotnet run --project tools/SMTx.Build -- <command>

      test            Build everything and run the tests
      data            Build data/map.json, the map data that ships with the app
      data --update   The same, after moving to CCP's newest export
      package <rid>   Make installers and update files in artifacts/packages
                      win-x64, linux-x64, osx-x64 or osx-arm64 (the last two on a Mac only)
                      android-arm64 for phones and tablets, android-x64 for emulators
                      browser for a website
      package <rid> --test <version> <folder>
                      The same with another version, for an app that looks for updates in a folder on this computer
      release <folder> --check
                      Look whether a folder has the packages of every system for a release
      release <folder>
                      Put them into a draft release on GitHub. A person publishes it
      site <version> <checkout> --check
                      Put the website of a published release into a checkout of the repository with the website
      site <version> <checkout>
                      The same, and commit and push it there, which publishes it
    """;

try
{
    var repo = Repository.Find();
    switch (args)
    {
        case ["test"]:
            Commands.Test(repo);
            return 0;
        case ["data"]:
            Commands.Data(repo, update: false);
            return 0;
        case ["data", "--update"]:
            Commands.Data(repo, update: true);
            return 0;
        case ["package", string rid]:
            Commands.Package(repo, rid, null);
            return 0;
        case ["package", string rid, "--test", string version, string feed]:
            Commands.Package(repo, rid, (version, feed));
            return 0;
        case ["release", string folder]:
            Commands.Release(repo, folder, checkOnly: false);
            return 0;
        case ["release", string folder, "--check"]:
            Commands.Release(repo, folder, checkOnly: true);
            return 0;
        case ["site", string version, string checkout]:
            Commands.Site(repo, version, checkout, checkOnly: false);
            return 0;
        case ["site", string version, string checkout, "--check"]:
            Commands.Site(repo, version, checkout, checkOnly: true);
            return 0;
        default:
            Console.Error.WriteLine(Usage);
            return 2;
    }
}
catch (BuildException error)
{
    Console.Error.WriteLine($"FAILED: {error.Message}");
    return 1;
}
