using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>Ships whose jump drives reach equally far and tire their pilots equally.</summary>
public enum JumpClass
{
    /// <summary>Titans and supercarriers.</summary>
    Supercapital,

    /// <summary>Dreadnoughts, carriers and force auxiliaries.</summary>
    Capital,

    CommandCarrier,
    LancerDreadnought,
    BlackOps,

    /// <summary>Jump freighters and the Rorqual.</summary>
    Industrial,

    /// <summary>No ship, but how far apart two jump bridges can stand.</summary>
    Ansiblex,
}

/// <summary>How far a ship jumps and how much that tires its pilot. The numbers are the attributes jumpDriveRange and jumpFatigueMultiplier of the ships in CCP's data.</summary>
/// <param name="Range">In light years.</param>
/// <param name="Fatigue">The part of the distance that counts for fatigue.</param>
public readonly record struct JumpDrive(double Range, double Fatigue)
{
    /// <summary>The skill Jump Drive Calibration at its best.</summary>
    public const int BestSkill = 5;

    /// <summary>The furthest that two jump bridges can be apart, in light years.</summary>
    public const double AnsiblexRange = 5;

    /// <param name="skill">The level of Jump Drive Calibration: a fifth of the ship's own range for each.</param>
    public static JumpDrive Of(JumpClass ship, int skill)
    {
        var (range, fatigue) = ship switch
        {
            JumpClass.Supercapital => (3.0, 1.0),
            JumpClass.Capital => (3.5, 1.0),
            JumpClass.CommandCarrier => (3.75, 1.0),
            JumpClass.LancerDreadnought => (4.0, 1.0),
            JumpClass.BlackOps => (4.0, 0.25),
            JumpClass.Ansiblex => (AnsiblexRange, 1.0),
            _ => (5.0, 0.1),
        };

        // Rounded, because 3 times 1.6 must not be a bit less than 4.8.
        return new JumpDrive(ship == JumpClass.Ansiblex ? range : Math.Round(range * (1 + (0.2 * Math.Clamp(skill, 0, BestSkill))), 6), fatigue);
    }
}

/// <summary>Ships of <see cref="JumpClass.Industrial"/>. They jump equally far, but each burns another amount of fuel.</summary>
public enum IndustrialShip
{
    Rhea,
    Anshar,
    Ark,
    Nomad,
    Rorqual,
}

/// <summary>What decides how many isotopes a jump takes, besides the class of the ship.</summary>
/// <param name="Conservation">The level of Jump Fuel Conservation.</param>
/// <param name="Industrial">Which ship it is if the class is <see cref="JumpClass.Industrial"/>.</param>
/// <param name="Freighters">The level of Jump Freighters. It counts only for those.</param>
public sealed record JumpFuel(int Conservation = JumpDrive.BestSkill, IndustrialShip Industrial = IndustrialShip.Rhea, int Freighters = JumpDrive.BestSkill)
{
    /// <summary>Isotopes for each light year. The numbers are the attribute jumpDriveConsumptionAmount of the ships in CCP's data. Null for a jump bridge, which burns no fuel of the ship.</summary>
    public double? PerLightYear(JumpClass ship)
    {
        double? amount = ship switch
        {
            JumpClass.Ansiblex => null,
            JumpClass.BlackOps => 700,
            JumpClass.Industrial => Industrial switch
            {
                IndustrialShip.Anshar => 9400,
                IndustrialShip.Ark => 8800,
                IndustrialShip.Nomad => 8200,
                IndustrialShip.Rorqual => 4000,
                _ => 10_000,
            },
            _ => 3000,
        };
        return amount * Left(Conservation) * (ship == JumpClass.Industrial && Industrial != IndustrialShip.Rorqual ? Left(Freighters) : 1);
    }

    /// <summary>Isotopes for a whole way, each jump rounded up. Null for jump bridges.</summary>
    public long? For(JumpRoute route, JumpClass ship) =>
        PerLightYear(ship) is { } amount ? route.Steps.Sum(step => (long)Math.Ceiling(Math.Round(step.LightYears * amount, 3))) : null;

    // A tenth less for each level.
    private static double Left(int skill) => 1 - (0.1 * Math.Clamp(skill, 0, JumpDrive.BestSkill));
}

/// <summary>How tired a pilot is after a jump. Both run out while time goes by.</summary>
/// <param name="Cooldown">Until the drive can be used again.</param>
/// <param name="Fatigue">Makes the next waits longer while it lasts.</param>
public readonly record struct JumpFatigue(TimeSpan Cooldown, TimeSpan Fatigue)
{
    private const double MostCooldown = 30, MostFatigue = 300;

    /// <summary>
    /// What a jump does: the wait is a tenth of the fatigue before it, or one minute and one more for each light year. The fatigue grows by one time for each light
    /// year, from ten minutes at least.
    /// </summary>
    public JumpFatigue Jump(double lightYears, JumpDrive drive)
    {
        double distance = 1 + (lightYears * drive.Fatigue), before = Fatigue.TotalMinutes;
        return new JumpFatigue(
            TimeSpan.FromMinutes(Math.Min(Math.Max(before / 10, distance), MostCooldown)),
            TimeSpan.FromMinutes(Math.Min(Math.Max(before, 10) * distance, MostFatigue)));
    }

    public JumpFatigue After(TimeSpan time) => new(Left(Cooldown, time), Left(Fatigue, time));

    private static TimeSpan Left(TimeSpan before, TimeSpan time) => before > time ? before - time : TimeSpan.Zero;
}

/// <param name="LightYears">From the system before. 0 for the start.</param>
/// <param name="Wait">Before this jump, until the drive is ready again after the last one.</param>
/// <param name="Tired">Right after arriving.</param>
/// <param name="Leg">Which stop this jump leads to, counted from 0. Several stops in a row can be the same system.</param>
public readonly record struct JumpStep(SystemId System, double LightYears, bool IsStop, TimeSpan Wait, JumpFatigue Tired, int Leg = 0);

/// <summary>A way for a ship with a jump drive.</summary>
/// <param name="Unreachable">The first stop that there is no way to. The steps end before it.</param>
public sealed record JumpRoute(ImmutableArray<JumpStep> Steps, SystemId? Unreachable = null)
{
    public static JumpRoute None { get; } = new([]);

    public int Jumps => Math.Max(Steps.Length - 1, 0);

    public double LightYears => Steps.Sum(step => step.LightYears);

    /// <summary>All waits on the way together, if every jump is made as soon as the drive is ready.</summary>
    public TimeSpan Waits => Steps.Aggregate(TimeSpan.Zero, (sum, step) => sum + step.Wait);
}
