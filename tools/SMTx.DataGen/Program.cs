using SMTx.Core.Maps;
using SMTx.DataGen;

const string Usage = """
    Usage: dotnet run --project tools/SMTx.DataGen -- [--update]

      (nothing)   Build data/map.json from the locked export and data/authored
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

    string output = Path.Combine(root, "data", "map.json");
    using var bytes = new MemoryStream();
    MapDataFile.Write(bytes, map);
    bool changed = !File.Exists(output) || !File.ReadAllBytes(output).AsSpan().SequenceEqual(bytes.GetBuffer().AsSpan(0, (int)bytes.Length));
    if (changed)
    {
        File.WriteAllBytes(output, bytes.ToArray());
    }

    foreach (string note in notes)
    {
        Console.WriteLine($"Note: {note}");
    }

    Console.WriteLine($"Export {map.Source.Release}, build {map.Source.Build}: {map.Regions.Length} regions, " +
        $"{map.Constellations.Length} constellations, {map.Systems.Length} systems, {map.Gates.Length} gates.");
    Console.WriteLine($"{output} ({bytes.Length / 1024} KB) {(changed ? "was updated" : "was already up to date")}.");
    return 0;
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
