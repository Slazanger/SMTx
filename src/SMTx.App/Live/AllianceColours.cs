using SkiaSharp;
using SMTx.Core.Organisations;
using SMTx.Map;

namespace SMTx.App.Live;

/// <summary>The colour of an alliance, to save.</summary>
/// <param name="Colour">With the alpha first, as a number.</param>
/// <param name="Seen">When its logo was looked at.</param>
public sealed record SavedColour(uint Colour, DateTimeOffset Seen);

/// <summary>
/// The colour that every alliance has on the maps and in the lists: the main one of its logo. It is kept, so that a restart neither asks for all logos again nor changes
/// the colours while they arrive. Use it on the UI thread.
/// </summary>
/// <param name="logoOf">An image file, or null while there is none. It is asked for then.</param>
internal sealed class AllianceColours(Func<AllianceId, byte[]?> logoOf, TimeProvider time)
{
    /// <summary>Nobody has this ID. The server answers with the picture that every alliance has until it sends in its own, and many never do.</summary>
    internal static readonly AllianceId Nobody = new(1);

    private static readonly TimeSpan KeptFor = TimeSpan.FromDays(30);
    private readonly Dictionary<long, SavedColour> _known = [];

    /// <summary>What to save.</summary>
    public Dictionary<long, SavedColour> Known => _known.Where(colour => IsFresh(colour.Value)).ToDictionary();

    public void Remember(IEnumerable<KeyValuePair<long, SavedColour>> colours)
    {
        foreach (var (id, colour) in colours.Where(colour => IsFresh(colour.Value)))
        {
            _known.TryAdd(id, colour);
        }
    }

    /// <summary>One that is made up from the ID stands in while the logo is not there, and for those that have none of their own.</summary>
    public SKColor Of(AllianceId alliance)
    {
        var known = _known.GetValueOrDefault(alliance.Value);
        if (known is not null && IsFresh(known))
        {
            return new SKColor(known.Colour);
        }

        // Both are asked for, whichever is missing.
        byte[]? logo = logoOf(alliance), usual = logoOf(Nobody);
        if (logo is null || usual is null)
        {
            return known is null ? LensColours.OfOwner(alliance.Value) : new SKColor(known.Colour);
        }

        var colour = logo.AsSpan().SequenceEqual(usual) || LogoColours.MainOf(logo) is not { } main ? LensColours.OfOwner(alliance.Value) : Told(main, alliance.Value);
        _known[alliance.Value] = new SavedColour((uint)colour, time.GetUtcNow());
        return colour;
    }

    /// <summary>Many logos are black and white. Without different greys, such neighbours would look like one alliance.</summary>
    private static SKColor Told(SKColor colour, long id) => colour.Red == colour.Green && colour.Green == colour.Blue ? SKColor.FromHsl(0, 0, 52 + (id % 7 * 5)) : colour;

    private bool IsFresh(SavedColour colour) => time.GetUtcNow() - colour.Seen < KeptFor;
}
