using SkiaSharp;

namespace SMTx.App.Travel;

/// <summary>A system as shown in a row of a panel.</summary>
/// <param name="Colour">The colour of its security, as on the map.</param>
/// <param name="TextColour">For text on that colour.</param>
public sealed record SystemLook(string Name, string Security, SKColor Colour, SKColor TextColour, string Region)
{
    /// <summary>The text for screen readers.</summary>
    public override string ToString() => $"{Name}, {Security}, {Region}";
}
