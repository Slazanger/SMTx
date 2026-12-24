namespace SMTx.App.Overlay;

/// <summary>What an overlay shows. Saved, so never rename one.</summary>
public enum OverlayMode
{
    /// <summary>The region around the character, with how much goes on in it.</summary>
    Hunter,

    /// <summary>What is near, in rows by the number of jumps.</summary>
    Gatherer,
}

/// <summary>Where one overlay was and how it was used.</summary>
/// <param name="X">In pixels of the whole desktop. Null if it was never placed.</param>
/// <param name="Width">In device-independent pixels.</param>
/// <param name="IsOpen">It opens again with the app.</param>
public sealed record SavedOverlay(int? X = null, int? Y = null, double Width = SavedOverlay.UsualSize, double Height = SavedOverlay.UsualSize, OverlayMode Mode = OverlayMode.Hunter, bool IsOpen = false)
{
    public const double UsualSize = 600, SmallestWidth = 220, SmallestHeight = 160;
}

/// <summary>How overlays look. All of them alike, as in SMT.</summary>
/// <param name="Ground">How solid the background is, from 0 to 1.</param>
/// <param name="Strength">The same for the map on it.</param>
/// <param name="Jumps">How far around the character an overlay goes.</param>
/// <param name="WholeRegion">Hunter mode shows the region and not only what is within the jumps.</param>
/// <param name="NpcKills">Hunter mode says how many computer players were killed. Otherwise it shows the security.</param>
/// <param name="NpcChange">Hunter mode colours the ground by whether that is more or less than an hour ago.</param>
/// <param name="Strip">The route as a row of dots.</param>
/// <param name="Windows">By the name of the character. An empty name is the overlay of whoever is active.</param>
public sealed record OverlaySettings(
    double Ground = OverlaySettings.UsualGround, double Strength = OverlaySettings.UsualStrength, int Jumps = OverlaySettings.UsualJumps, bool WholeRegion = true, bool NpcKills = true, bool NpcChange = true, bool Strip = true,
    IReadOnlyDictionary<string, SavedOverlay>? Windows = null)
{
    public const double UsualGround = 0.35, UsualStrength = 0.9;

    /// <summary>Less than this could not be found again.</summary>
    public const double Faintest = 0.05;

    public const int UsualJumps = 5, MostJumps = 10;

    /// <summary>The same with numbers that make sense, whatever somebody wrote into the file.</summary>
    internal OverlaySettings Checked => this with { Ground = Part(Ground), Strength = Part(Strength), Jumps = Math.Clamp(Jumps, 1, MostJumps) };

    public SavedOverlay Window(string key) => Windows?.GetValueOrDefault(key) ?? new();

    public OverlaySettings With(string key, SavedOverlay window) => this with
    {
        Windows = new Dictionary<string, SavedOverlay>(Windows ?? new Dictionary<string, SavedOverlay>()) { [key] = window },
    };

    private static double Part(double value) => double.IsNaN(value) ? 1 : Math.Clamp(value, Faintest, 1);
}
