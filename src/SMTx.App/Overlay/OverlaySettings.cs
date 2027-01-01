namespace SMTx.App.Overlay;

/// <summary>What an overlay shows. The names are saved, so never rename one.</summary>
public enum OverlayMode
{
    /// <summary>The region around the character, with the activity in it.</summary>
    Hunter,

    /// <summary>The systems nearby, in rows by number of jumps.</summary>
    Gatherer,
}

/// <summary>The position, size and state of one overlay.</summary>
/// <param name="X">In pixels of the whole desktop. Null if the overlay was never placed.</param>
/// <param name="Width">In device-independent pixels.</param>
/// <param name="IsOpen">Whether the overlay opens again with the app.</param>
public sealed record SavedOverlay(int? X = null, int? Y = null, double Width = SavedOverlay.DefaultSize, double Height = SavedOverlay.DefaultSize, OverlayMode Mode = OverlayMode.Hunter, bool IsOpen = false)
{
    public const double DefaultSize = 600, SmallestWidth = 220, SmallestHeight = 160;
}

/// <summary>The appearance of overlays, shared by all of them, as in SMT.</summary>
/// <param name="Background">The opacity of the background, from 0 to 1.</param>
/// <param name="Strength">The opacity of the map on it.</param>
/// <param name="Jumps">The radius around the character that an overlay covers.</param>
/// <param name="WholeRegion">Hunter mode shows the whole region instead of only the systems within the radius.</param>
/// <param name="NpcKills">Hunter mode shows the number of NPC kills. Otherwise it shows the security status.</param>
/// <param name="NpcChange">Hunter mode colours the background by whether NPC kills went up or down compared with an hour ago.</param>
/// <param name="Strip">Show the route as a row of dots.</param>
/// <param name="Windows">Overlays by character name. An empty name is the overlay of the active character.</param>
public sealed record OverlaySettings(
    double Background = OverlaySettings.DefaultBackground, double Strength = OverlaySettings.DefaultStrength, int Jumps = OverlaySettings.DefaultJumps, bool WholeRegion = true, bool NpcKills = true, bool NpcChange = true, bool Strip = true,
    IReadOnlyDictionary<string, SavedOverlay>? Windows = null)
{
    public const double DefaultBackground = 0.35, DefaultStrength = 0.9;

    /// <summary>Anything fainter would be impossible to find again.</summary>
    public const double Faintest = 0.05;

    public const int DefaultJumps = 5, MaxJumps = 10;

    /// <summary>The same settings with all numbers limited to sensible values, whatever was written into the file.</summary>
    internal OverlaySettings Checked => this with { Background = Part(Background), Strength = Part(Strength), Jumps = Math.Clamp(Jumps, 1, MaxJumps) };

    public SavedOverlay Window(string key) => Windows?.GetValueOrDefault(key) ?? new();

    public OverlaySettings With(string key, SavedOverlay window) => this with
    {
        Windows = new Dictionary<string, SavedOverlay>(Windows ?? new Dictionary<string, SavedOverlay>()) { [key] = window },
    };

    private static double Part(double value) => double.IsNaN(value) ? 1 : Math.Clamp(value, Faintest, 1);
}
