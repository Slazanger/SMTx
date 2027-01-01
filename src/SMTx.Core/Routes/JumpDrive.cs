using System.Collections.Immutable;
using SMTx.Core.Maps;

namespace SMTx.Core.Routes;

/// <summary>Ships whose jump drives have the same range and cause the same fatigue.</summary>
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

    /// <summary>Not a ship, but the maximum distance between two jump bridges.</summary>
    Ansiblex,
}

/// <summary>
/// A ship's jump range and the fatigue that its jumps cause. The numbers are the ships' jumpDriveRange and jumpFatigueMultiplier attributes in CCP's data.
/// </summary>
/// <param name="Range">In light years.</param>
/// <param name="Fatigue">The share of the distance that counts towards fatigue.</param>
public readonly record struct JumpDrive(double Range, double Fatigue)
{
    /// <summary>The highest level of the skill Jump Drive Calibration.</summary>
    public const int BestSkill = 5;

    /// <summary>The maximum distance between two jump bridges, in light years.</summary>
    public const double AnsiblexRange = 5;

    /// <param name="skill">The level of Jump Drive Calibration. Each level adds a fifth of the ship's base range.</param>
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

        // Rounded, because 3 times 1.6 must not come out slightly below 4.8.
        return new JumpDrive(ship == JumpClass.Ansiblex ? range : Math.Round(range * (1 + (0.2 * Math.Clamp(skill, 0, BestSkill))), 6), fatigue);
    }
}

/// <summary>Ships of <see cref="JumpClass.Industrial"/>. They have the same jump range, but each uses a different amount of fuel.</summary>
public enum IndustrialShip
{
    Rhea,
    Anshar,
    Ark,
    Nomad,
    Rorqual,
}

/// <summary>What determines how many isotopes a jump uses, besides the ship's class.</summary>
/// <param name="Conservation">The level of Jump Fuel Conservation.</param>
/// <param name="Industrial">The ship used if the class is <see cref="JumpClass.Industrial"/>.</param>
/// <param name="Freighters">The level of Jump Freighters. Only applies to jump freighters.</param>
public sealed record JumpFuel(int Conservation = JumpDrive.BestSkill, IndustrialShip Industrial = IndustrialShip.Rhea, int Freighters = JumpDrive.BestSkill)
{
    /// <summary>
    /// Isotopes per light year. The numbers are the ships' jumpDriveConsumptionAmount attribute in CCP's data. Null for a jump bridge, which uses none of the
    /// ship's fuel.
    /// </summary>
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

    /// <summary>Isotopes for a whole route, with each jump rounded up. Null for jump bridges.</summary>
    public long? For(JumpRoute route, JumpClass ship) =>
        PerLightYear(ship) is { } amount ? route.Steps.Sum(step => (long)Math.Ceiling(Math.Round(step.LightYears * amount, 3))) : null;

    // A tenth less per level.
    private static double Left(int skill) => 1 - (0.1 * Math.Clamp(skill, 0, JumpDrive.BestSkill));
}

/// <summary>A pilot's cooldown and fatigue after a jump. Both run out over time.</summary>
/// <param name="Cooldown">The time until the drive can be used again.</param>
/// <param name="Fatigue">Makes the next cooldowns longer while it lasts.</param>
public readonly record struct JumpFatigue(TimeSpan Cooldown, TimeSpan Fatigue)
{
    private const double MostCooldown = 30, MostFatigue = 300;

    /// <summary>
    /// The effect of a jump. The cooldown is a tenth of the previous fatigue, or one minute plus one more per light year, whichever is longer. The fatigue, counted as at least
    /// ten minutes, grows by its own amount for each light year.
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

/// <param name="LightYears">The distance from the previous system. 0 for the start.</param>
/// <param name="Wait">The wait before this jump, until the drive is ready again after the previous one.</param>
/// <param name="Tired">The fatigue and cooldown right after arriving.</param>
/// <param name="Leg">The index of the stop that this jump leads to, counted from 0. Several stops in a row can be the same system.</param>
public readonly record struct JumpStep(SystemId System, double LightYears, bool IsStop, TimeSpan Wait, JumpFatigue Tired, int Leg = 0);

/// <summary>A route for a ship with a jump drive.</summary>
/// <param name="Unreachable">The first stop that cannot be reached. The steps end before it.</param>
public sealed record JumpRoute(ImmutableArray<JumpStep> Steps, SystemId? Unreachable = null)
{
    public static JumpRoute None { get; } = new([]);

    public int Jumps => Math.Max(Steps.Length - 1, 0);

    public double LightYears => Steps.Sum(step => step.LightYears);

    /// <summary>The total waiting time on the route, if every jump is made as soon as the drive is ready.</summary>
    public TimeSpan Waits => Steps.Aggregate(TimeSpan.Zero, (sum, step) => sum + step.Wait);
}
