using SkiaSharp;

namespace SMTx.App.Travel;

/// <summary>A system as a row of a panel shows it.</summary>
/// <param name="Colour">Of its security, as on the map.</param>
/// <param name="TextColour">For text on that colour.</param>
public sealed record SystemLook(string Name, string Security, SKColor Colour, SKColor TextColour, string Region)
{
    /// <summary>What a screen reader says.</summary>
    public override string ToString() => $"{Name}, {Security}, {Region}";
}
