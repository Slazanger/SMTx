using SMTx.MapCheck;

const string Usage = """
    Usage: dotnet run -c Release --project tools/SMTx.MapCheck -- <command>

      pictures [region ...]   Draw regions (all of them if none are named) in both layouts, into artifacts/map-pictures
      live-pictures [...]     The same, with made-up intel and characters
      background-pictures [...]   The same, with a made-up owner for every system and a danger zone, and the zone without the owners
      region-pictures [region ...]
                              Draw regions on their own, with the systems beyond their gates
      overlay-pictures [system ...]
                              Draw what overlays show around a system in both modes, over a stand-in for the game
      fake-session <folder>   Write a made-up EVE log folder, as if two characters were playing, until Ctrl+C or for 10 minutes.
                              Choose the folder in SMTx to see live intel without EVE
      speed                   Move around in a real window with intel on the map and print how long frames take (35 seconds)
      speed-with-overlays     The same as speed, with two overlays above the map
      speed-without-intel     The same on an empty map, to compare
      icons                   Draw the icon files of the app again, after its picture was changed
    """;

switch (args)
{
    case ["pictures", .. var regions]:
        return Pictures.Draw(regions, live: false);
    case ["live-pictures", .. var regions]:
        return Pictures.Draw(regions, live: true);
    case ["background-pictures", .. var regions]:
        return Pictures.Draw(regions, live: false, background: true);
    case ["region-pictures", .. var regions]:
        return Pictures.DrawRegions(regions);
    case ["overlay-pictures", .. var systems]:
        return Pictures.DrawOverlays(systems);
    case ["fake-session", var folder]:
        return FakeSession.Run(folder);
    case ["speed"]:
        return Speed.Run(live: true);
    case ["speed-with-overlays"]:
        return Speed.Run(live: true, overlays: true);
    case ["speed-without-intel"]:
        return Speed.Run(live: false);
    case ["icons"]:
        IconFiles.Write(Path.Combine("src", "SMTx.Desktop", "Assets"));
        return 0;
    default:
        Console.Error.WriteLine(Usage);
        return 2;
}
