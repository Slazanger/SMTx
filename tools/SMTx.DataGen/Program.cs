using SMTx.Core.Maps;
using SMTx.DataGen;

const string Usage = """
    Usage: dotnet run --project tools/SMTx.DataGen -- [--update]

      (nothing)   Build data/map.json, data/ships.json and data/implants.json from the locked export and data/authored
      --update    Lock the newest export first, then build
    """;

if (args is not ([] or ["--update"]))
{
    Console.Error.WriteLine(Usage);
    return 2;
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

try
{
    string root = FindRoot();
    var store = new ExportStore(Path.Combine(root, "data", "sde.lock.json"), Path.Combine(root, "artifacts", "sde"));
    var export = args is ["--update"] ? await store.UpdateAsync(stop.Token) : await store.OpenAsync(stop.Token);
    var authored = AuthoredData.Load(Path.Combine(root, "data", "authored"));
    var (map, notes) = MapBuilder.Build(export, authored);

    var ships = ShipBuilder.Build(export, authored);
    var implants = ImplantBuilder.Build(export);
    var (mapFile, mapNews) = Save("map.json", stream => MapDataFile.Write(stream, map));
    var (shipFile, shipNews) = Save("ships.json", ships.Write);
    var (implantFile, implantNews) = Save("implants.json", implants.Write);

    foreach (string note in notes)
    {
        Console.WriteLine($"Note: {note}");
    }

    Console.WriteLine($"Export {map.Source.Release}, build {map.Source.Build}: {map.Regions.Length} regions, " +
        $"{map.Constellations.Length} constellations, {map.Systems.Length} systems, {map.Gates.Length} gates, {ships.Ships.Length} ships, {ships.Others.Length} other things to lose, {implants.All.Length} implants.");
    Console.WriteLine($"{mapFile} {mapNews}.");
    Console.WriteLine($"{shipFile} {shipNews}.");
    Console.WriteLine($"{implantFile} {implantNews}.");
    return 0;

    (string Path, string News) Save(string name, Action<Stream> write)
    {
        string path = Path.Combine(root, "data", name);
        using var bytes = new MemoryStream();
        write(bytes);
        byte[] made = bytes.ToArray();
        bool changed = !File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(made);
        if (changed)
        {
            File.WriteAllBytes(path, made);
        }

        return (path, $"({made.Length / 1024} KB) {(changed ? "was updated" : "was already up to date")}");
    }
}
catch (DataGenException error)
{
    Console.Error.WriteLine($"FAILED: {error.Message}");
    return 1;
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
    Console.Error.WriteLine("Stopped.");
    return 1;
}

static string FindRoot()
{
    foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
    {
        for (var folder = new DirectoryInfo(start); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "SMTx.slnx")))
            {
                return folder.FullName;
            }
        }
    }

    throw new DataGenException("SMTx.slnx was not found. Run this from inside the SMTx repository.");
}
