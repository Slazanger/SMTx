using System.Globalization;

namespace SMTx.Core.Maps;

public enum SecurityClass
{
    High,
    Low,
    Null,
}

/// <summary>A system's security status. The game works with the exact value but shows it with one decimal.</summary>
public readonly record struct SecurityStatus(double Exact)
{
    /// <summary>High security starts at 0.45, which is shown as 0.5.</summary>
    public SecurityClass Class => Exact >= 0.45 ? SecurityClass.High : Exact > 0 ? SecurityClass.Low : SecurityClass.Null;

    /// <summary>
    /// The value shown in the game. Anything just above zero is shown as 0.1, so that low security never looks like null security.
    /// </summary>
    public double Rounded => Exact is > 0 and < 0.05 ? 0.1 : Math.Round(Exact, 1, MidpointRounding.AwayFromZero) + 0.0;

    public string ToShortText() => Rounded.ToString("0.0", CultureInfo.InvariantCulture);

    public string ToExactText() => Exact.ToString("0.00##", CultureInfo.InvariantCulture);
}
