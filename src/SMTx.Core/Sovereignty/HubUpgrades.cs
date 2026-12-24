using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SMTx.Core.Maps;

namespace SMTx.Core.Sovereignty;

/// <summary>Something that is built into a sovereignty hub.</summary>
/// <param name="Name">In the language of whoever wrote it down.</param>
/// <param name="Level">0 for one without levels.</param>
/// <param name="IsOnline">Null if it is not known.</param>
public sealed record HubUpgrade(int Slot, string Name, int Level, bool? IsOnline)
{
    public string FullName => Level > 0 ? string.Create(CultureInfo.InvariantCulture, $"{Name} {Level}") : Name;
}

/// <summary>Reads and writes lists of upgrades in the form of SMT: the name of a system, and below it a line for each slot with its number, the upgrade, its level and its state.</summary>
public static partial class HubText
{
    private const string Hub = "Sovereignty Hub ";

    /// <param name="Systems">Only those that were named. A system without upgrades is one whose hub is empty.</param>
    /// <param name="Loose">Upgrades above which no system was named.</param>
    /// <param name="Unknown">Lines that are neither.</param>
    public sealed record Found(ImmutableDictionary<SystemId, ImmutableArray<HubUpgrade>> Systems, ImmutableArray<HubUpgrade> Loose, ImmutableArray<string> Unknown)
    {
        public bool HasUpgrades => !Loose.IsEmpty || Systems.Values.Any(upgrades => !upgrades.IsEmpty);

        /// <summary>No other list is like it: some line says whether an upgrade is online, or there are only names of systems with upgrades below.</summary>
        public bool IsSure => (Loose.IsEmpty && Unknown.IsEmpty && HasUpgrades) || Loose.Concat(Systems.Values.SelectMany(upgrades => upgrades)).Any(upgrade => upgrade.IsOnline is not null);
    }

    public static Found Read(string text, SystemNames names)
    {
        var systems = ImmutableDictionary.CreateBuilder<SystemId, ImmutableArray<HubUpgrade>>();
        var loose = ImmutableArray.CreateBuilder<HubUpgrade>();
        var unknown = ImmutableArray.CreateBuilder<string>();
        SystemId? system = null;
        bool isLost = false;
        foreach (string line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            // Names first, because some begin with a digit, such as 1DH-SX.
            string name = line.StartsWith(Hub, StringComparison.OrdinalIgnoreCase) ? line[Hub.Length..] : line;
            if (names.Find(name) is { } found)
            {
                (system, isLost) = (found, false);
                systems[found] = [];
            }
            else if (Upgrade().Match(line) is { Success: true } match)
            {
                var upgrade = new HubUpgrade(
                    int.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture), match.Groups[2].Value, match.Groups[3].Success ? int.Parse(match.Groups[3].ValueSpan, CultureInfo.InvariantCulture) : 0,
                    match.Groups[4].Success ? match.Groups[4].Value.Equals("Online", StringComparison.OrdinalIgnoreCase) : null);
                if (system is { } known)
                {
                    systems[known] = systems[known].Add(upgrade);
                }
                else if (!isLost)
                {
                    loose.Add(upgrade);
                }
            }
            else
            {
                // What follows belongs to a system that nobody knows, not to the one before.
                (system, isLost) = (null, true);
                unknown.Add(line);
            }
        }

        return new(systems.ToImmutable(), loose.ToImmutable(), unknown.ToImmutable());
    }

    public static string Write(IEnumerable<(string System, ImmutableArray<HubUpgrade> Upgrades)> systems)
    {
        var text = new StringBuilder();
        foreach (var (system, upgrades) in systems)
        {
            text.Append(text.Length > 0 ? "\n" : "").Append(system).Append('\n');
            foreach (var upgrade in upgrades)
            {
                text.Append(CultureInfo.InvariantCulture, $"{upgrade.Slot}\t{upgrade.FullName}{upgrade.IsOnline switch { true => "\tOnline", false => "\tOffline", _ => "" }}\n");
            }
        }

        return text.ToString();
    }

    [GeneratedRegex(@"^(\d{1,2})\s+(\p{L}.*?)(?:\s+([0-9]))?(?:\s+(Online|Offline))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Upgrade();
}
