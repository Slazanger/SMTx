using SMTx.Tests.Shared;

namespace SMTx.MapCheck;

/// <summary>Writes logs as if from two EVE clients in Delve, with invented players in the intel channel.</summary>
internal static class FakeSession
{
    private static readonly (string Sender, string Text)[] Reports =
    [
        ("Example Scout", "PR-8CA  Example Hostile  Other Example Name  +3 sabres"),
        ("Example Miner", "1DQ1-A nv"),
        ("Example Scout", "going NOL gate"),
        ("Example Hauler", "K-6K16  loki"),
        ("Example Miner", "G-M5L3 clr"),
        ("Example Scout", "status PR-8CA?"),
        ("Example Hauler", "5 neuts in FWST-8"),
        ("Example Scout", "PR-8CA clear"),
        ("Example Miner", "T5ZI-S  Third Example Hostile  Stiletto"),
        ("Example Hauler", "3 interceptors on D-W7F0 gate"),
        ("Example Scout", "SVM-3K x12 ishtars https://dscan.info/v/example"),
    ];

    private static readonly string[] Route = ["1DQ1-A", "MO-GZ5", "8WA-Z6", "MO-GZ5"];

    public static int Run(string folder)
    {
        folder = Path.GetFullPath(folder);
        if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Console.Error.WriteLine($"{folder} is not empty. Name a new folder, so that nothing of yours is mixed up with this.");
            return 2;
        }

        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };

        // Not disposed, because that would delete the folder while SMTx may still be showing it.
        var logs = new FakeLogs(TimeProvider.System, folder: folder);
        using var local = logs.Join("Local");
        using var second = logs.Join("Local", FakeLogs.Other, FakeLogs.OtherId);
        using var intel = logs.Join("Example Intel");
        using var game = logs.Play();
        local.Arrive(Route[0]);
        second.Arrive("319-3D");
        Console.WriteLine($"Writing to {folder}. Stop with Ctrl+C.");
        for (int step = 0; !stop.IsCancellationRequested; step++)
        {
            var (sender, text) = Reports[step % Reports.Length];
            intel.Say(sender, text);
            second.Say("Example Trader", "o7");
            if (step % 5 == 4)
            {
                local.Arrive(Route[(step / 5 + 1) % Route.Length]);
            }

            switch (step % 12)
            {
                case 3:
                    game.Event("notify", "Your cloak deactivates due to proximity to a nearby Stargate.");
                    break;
                case 5 or 6:
                    game.Event("hint", "Attempting to join a channel");
                    break;
                case 7:
                    game.Event("warning", "The price you have chosen is 682.89% above regional average.");
                    break;
                case 8 or 9:
                    game.Event("combat", "<color=0xffcc0000><b>57</b> <color=0x77ffffff><font size=10>from</font> <b><color=0xffffffff>Example Hostile</b><font size=10><color=0x77ffffff> - Hits");
                    break;
            }

            stop.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(6));
        }

        return 0;
    }
}
