using SMTx.Core.ClientLogs;
using SMTx.Core.Intel;
using SMTx.Core.Kills;
using SMTx.Core.Maps;

namespace SMTx.Core.Alerts;

/// <summary>Something the player should know now.</summary>
/// <param name="Actions">What to do, combined from every rule that triggered this alert.</param>
/// <param name="System">Where it happened, if known.</param>
/// <param name="Character">The character it happened to, or the one nearest to a report. For a danger zone, the nearest character whose zone it is in.</param>
/// <param name="Jumps">The distance from that character.</param>
/// <param name="Report">For reports.</param>
/// <param name="Line">For lines of a game log.</param>
/// <param name="Kill">For kills.</param>
public sealed record Alert(
    AlertTrigger Trigger, AlertActions Actions, string Sound, DateTimeOffset Time, SystemId? System, string? Character, int? Jumps, IntelReport? Report = null, GameLine? Line = null,
    Kill? Kill = null);

/// <summary>A character, as far as alerts are concerned.</summary>
/// <param name="JumpsTo">The distance to a system. Null if there is no route.</param>
/// <param name="DangerJumps">Null if the danger zone is off.</param>
/// <param name="IsMuted">The player wants no alerts about this character.</param>
public sealed record AlertCharacter(string Name, SystemId? System, int? DangerJumps, Func<SystemId, int?> JumpsTo, bool IsMuted = false);

/// <summary>Decides which events are worth an alert. Only remembers when it last alerted. Not thread-safe.</summary>
public sealed class AlertEngine
{
    private const string Decloaked = "Your cloak deactivates due to ", PulseFromObservatory = "cloak deactivates due to a pulse from a Mobile Observatory";

    /// <summary>Kills can arrive late. An old one is no longer news.</summary>
    public static readonly TimeSpan KillsHold = TimeSpan.FromMinutes(10);

    private readonly Dictionary<(string Rule, string Subject), DateTimeOffset> _last = [];

    /// <summary>The alert for a new report, or for a new message in one. Null for none.</summary>
    /// <param name="marked">The bookmarked systems that the player wants alerts about.</param>
    public Alert? On(IntelReport report, IReadOnlyList<AlertRule> rules, IReadOnlyCollection<AlertCharacter> online, DateTimeOffset now, IReadOnlySet<SystemId>? marked = null)
    {
        if (report.IsOld || report.Latest.IsQuestion || report.IsClear)
        {
            return null;
        }

        var places = report.Places.Where(place => !place.IsClear).Select(place => place.System!.Value).ToList();
        return Near(AlertTrigger.Report, [.. rules.Where(rule => HasText(rule, report.Sender, report.Latest.Text))], places, report.Time, online, marked, now) is { } alert ? alert with { Report = report } : null;
    }

    /// <summary>The alert for a kill. Null for none.</summary>
    /// <param name="marked">The bookmarked systems that the player wants alerts about.</param>
    public Alert? On(Kill kill, IReadOnlyList<AlertRule> rules, IReadOnlyCollection<AlertCharacter> online, DateTimeOffset now, IReadOnlySet<SystemId>? marked = null) =>
        now - kill.Time > KillsHold || kill.IsNpc ? null : Near(AlertTrigger.Kill, rules, [kill.System], kill.Time, online, marked, now) is { } alert ? alert with { Kill = kill } : null;

    /// <summary>The alert for a line of a game log. Null for none.</summary>
    /// <param name="system">The character's location.</param>
    public Alert? On(GameLine line, IReadOnlyList<AlertRule> rules, SystemId? system, DateTimeOffset now)
    {
        if (line.IsOld || TriggerOf(line) is not { } trigger)
        {
            return null;
        }

        // Every rule has to see the hit, because each hit extends the fight for that rule.
        var chosen = rules.Where(rule => rule.IsOn && rule.Trigger == trigger && HasText(rule, line.Listener, line.Text) && IsFor(rule, line.Listener))
            .Where(rule => IsTimeFor(rule, line.Listener, now, extend: trigger == AlertTrigger.UnderAttack)).ToList();
        return chosen.Count == 0 ? null : Join(trigger, chosen, line.Time, (system, line.Listener, 0)) with { Line = line };
    }

    /// <summary>What a line of a game log reports. Null if it is of no interest. EVE only writes these lines in English and the client's language.</summary>
    public static AlertTrigger? TriggerOf(GameLine line)
    {
        if (line.Incoming)
        {
            return AlertTrigger.UnderAttack;
        }

        if (line.Text.Contains(PulseFromObservatory, StringComparison.OrdinalIgnoreCase))
        {
            return AlertTrigger.DecloakedByObservatory;
        }

        return !line.Text.Contains(Decloaked, StringComparison.OrdinalIgnoreCase) ? null
            : line.Text.Contains("Stargate", StringComparison.OrdinalIgnoreCase) ? AlertTrigger.DecloakedByGate
            : AlertTrigger.Decloaked;
    }

    /// <summary>An alert about one or more systems, from the rules that consider them near enough.</summary>
    private Alert? Near(
        AlertTrigger trigger, IReadOnlyList<AlertRule> rules, List<SystemId> places, DateTimeOffset time, IReadOnlyCollection<AlertCharacter> online, IReadOnlySet<SystemId>? marked, DateTimeOffset now)
    {
        var chosen = new List<(AlertRule Rule, (SystemId? System, string? Character, int? Jumps) Nearest)>();
        foreach (var rule in rules.Where(rule => rule.IsOn && rule.Trigger == trigger))
        {
            // If there are several systems, the alert is about the bookmarked one.
            var about = rule.Area == AlertArea.Bookmarks && marked is not null && places.Any(marked.Contains) ? [.. places.Where(marked.Contains)] : places;
            var wanted = online.Where(character => IsFor(rule, character.Name)).ToList();
            var characters = wanted.Where(character => !character.IsMuted).ToList();

            // This is not the same as an unknown distance: the player chose to ignore everybody it could be measured from.
            if (characters.Count == 0 && wanted.Count > 0 && rule.Area is (AlertArea.Jumps or AlertArea.DangerZone))
            {
                continue;
            }

            var near = Nearest(about, characters);
            if (rule.Area == AlertArea.DangerZone && near.Jumps is not null)
            {
                // A character with the system in their danger zone counts, even if one without a zone is nearer.
                near = Nearest(about, characters, inZone: true);
                if (near.Jumps is null)
                {
                    continue;
                }
            }

            bool isNear = rule.Area switch
            {
                AlertArea.Jumps => near.Jumps is { } jumps ? jumps <= rule.Jumps : rule.AlsoUnknown,
                AlertArea.DangerZone => near.Jumps is not null || rule.AlsoUnknown,
                AlertArea.Bookmarks => about.Count == 0 ? rule.AlsoUnknown : marked?.Contains(about[0]) == true,
                _ => true,
            };
            if (isNear && IsTimeFor(rule, about.Count > 0 ? string.Join(',', about) : "", now))
            {
                chosen.Add((rule, near));
            }
        }

        if (chosen.Count == 0)
        {
            return null;
        }

        // If several rules apply, the danger zone rule knows best which character is affected.
        var zone = chosen.Find(choice => choice.Rule.Area == AlertArea.DangerZone && choice.Nearest.Jumps is not null);
        return Join(trigger, [.. chosen.Select(choice => choice.Rule)], time, (zone.Rule is null ? chosen[0] : zone).Nearest);
    }

    private static bool HasText(AlertRule rule, string from, string text) =>
        rule.Texts is null || rule.Texts.All(string.IsNullOrWhiteSpace) || IntelFilters.Matches(rule.Texts, text) || IntelFilters.Matches(rule.Texts, from);

    private static bool IsFor(AlertRule rule, string character) => rule.Characters is not { Count: > 0 } wanted || wanted.Contains(character);

    private static (SystemId? System, string? Character, int? Jumps) Nearest(List<SystemId> places, List<AlertCharacter> characters, bool inZone = false)
    {
        (SystemId? System, string? Character, int? Jumps) best = (places.Count > 0 ? places[0] : null, null, null);
        foreach (var character in characters)
        {
            foreach (var place in places)
            {
                if (character.JumpsTo(place) is { } jumps && !(best.Jumps <= jumps) && (!inZone || jumps <= character.DangerJumps))
                {
                    best = (place, character.Name, jumps);
                }
            }
        }

        return best;
    }

    private static Alert Join(AlertTrigger trigger, List<AlertRule> rules, DateTimeOffset time, (SystemId? System, string? Character, int? Jumps) where) => new(
        trigger, rules.Aggregate(AlertActions.None, (all, rule) => all | rule.Actions), (rules.FirstOrDefault(rule => rule.Actions.HasFlag(AlertActions.Sound)) ?? rules[0]).Sound,
        time, where.System, where.Character, where.Jumps);

    private bool IsTimeFor(AlertRule rule, string subject, DateTimeOffset now, bool extend = false)
    {
        var key = (rule.Id, subject);
        bool isQuiet = _last.TryGetValue(key, out var last) && (now - last).Duration() < TimeSpan.FromSeconds(rule.QuietSeconds);
        if (!isQuiet || extend)
        {
            _last[key] = now;
        }

        return !isQuiet;
    }
}
