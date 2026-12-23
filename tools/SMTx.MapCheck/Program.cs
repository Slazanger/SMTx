using SMTx.MapCheck;

const string Usage = """
    Usage: dotnet run -c Release --project tools/SMTx.MapCheck -- <command>

      pictures [region ...]   Draw regions (all of them if none are named) in both layouts, into artifacts/map-pictures
      speed                   Move around in a real window and print how long frames take (35 seconds)
    """;

switch (args)
{
    case ["pictures", .. var regions]:
        return Pictures.Draw(regions);
    case ["speed"]:
        return Speed.Run();
    default:
        Console.Error.WriteLine(Usage);
        return 2;
}
