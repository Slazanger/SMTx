using SMTx.Build;

const string Usage = """
    Usage: dotnet run --project tools/SMTx.Build -- <command>

      test            Build everything and run the tests
      data            Build the map data that ships with the app (phase 1, not implemented yet)
      package <rid>   Make a package in artifacts/packages
                      win-x64, linux-x64, osx-x64 or osx-arm64 (the last two on a Mac only)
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
            Commands.Data(repo);
            return 0;
        case ["package", string rid]:
            Commands.Package(repo, rid);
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
