using SMTx.Core.ClientLogs;
using SMTx.Core.Intel;
using SMTx.Core.Kills;
using SMTx.Core.Maps;

namespace SMTx.Core.Alerts;

/// <summary>Something the player should know now.</summary>
/// <param name="Actions">What to do, from every rule that wanted this alert.</param>
/// <param name="System">Where it is, if that is known.</param>
/// <param name="Character">The character it happened to, or the nearest one to a report. For a danger zone, the nearest one of those whose zone it is in.</param>
/// <param name="Jumps">How far away it is from that character.</param>
/// <param name="Report">For reports.</param>
/// <param name="Line">For what a game log said.</param>
/// <param name="Kill">For kills.</param>
public sealed record Alert(
    AlertTrigger Trigger, AlertActions Actions, string Sound, DateTimeOffset Time, SystemId? System, string? Character, int? Jumps, IntelReport? Report = null, GameLine? Line = null,
    Kill? Kill = null);

/// <summary>A character, as far as alerts are concerned.</summary>
/// <param name="JumpsTo">How far it is to a system, or null if there is no way.</param>
/// <param name="DangerJumps">Null if the danger zone is off.</param>
/// <param name="IsMuted">The player wants no alerts about this one.</param>
public sealed record AlertCharacter(string Name, SystemId? System, int? DangerJumps, Func<SystemId, int?> JumpsTo, bool IsMuted = false);

/// <summary>Decides which news are worth an alert. Remembers only when it last did. Not safe for several threads.</summary>
public sealed class AlertEngine
{
    private const string Decloaked = "Your cloak deactivates due to ", PulseFromObservatory = "cloak deactivates due to a pulse from a Mobile Observatory";

    /// <summary>Kills can arrive late. One of a while ago is no news.</summary>
    public static readonly TimeSpan KillsHold = TimeSpan.FromMinutes(10);

    private readonly Dictionary<(string Rule, string Subject), DateTimeOffset> _last = [];

    /// <summary>What a new report, or a new message in one, means. Null for nothing.</summary>
    /// <param name="marked">The systems with a bookmark that the player wants to hear about.</param>
    public Alert? On(IntelReport report, IReadOnlyList<AlertRule> rules, IReadOnlyCollection<AlertCharacter> online, DateTimeOffset now, IReadOnlySet<SystemId>? marked = null)
    {
        if (report.IsOld || report.Latest.IsQuestion || report.IsClear)
        {
            return null;
        }

        var places = report.Places.Where(place => !place.IsClear).Select(place => place.System!.Value).ToList();
        return Near(AlertTrigger.Report, [.. rules.Where(rule => HasText(rule, report.Sender, report.Latest.Text))], places, report.Time, online, marked, now) is { } alert ? alert with { Report = report } : null;
    }

    /// <summary>What a kill means. Null for nothing.</summary>
    /// <param name="marked">The systems with a bookmark that the player wants to hear about.</param>
    public Alert? On(Kill kill, IReadOnlyList<AlertRule> rules, IReadOnlyCollection<AlertCharacter> online, DateTimeOffset now, IReadOnlySet<SystemId>? marked = null) =>
        now - kill.Time > KillsHold || kill.IsNpc ? null : Near(AlertTrigger.Kill, rules, [kill.System], kill.Time, online, marked, now) is { } alert ? alert with { Kill = kill } : null;

    /// <summary>What a line of a game log means. Null for nothing.</summary>
    /// <param name="system">Where the character is.</param>
    public Alert? On(GameLine line, IReadOnlyList<AlertRule> rules, SystemId? system, DateTimeOffset now)
    {
        if (line.IsOld || TriggerOf(line) is not { } trigger)
        {
            return null;
        }

        // Every rule has to see the hit, because it makes its fight last longer.
        var chosen = rules.Where(rule => rule.IsOn && rule.Trigger == trigger && HasText(rule, line.Listener, line.Text) && IsFor(rule, line.Listener))
            .Where(rule => IsTimeFor(rule, line.Listener, now, extend: trigger == AlertTrigger.UnderAttack)).ToList();
        return chosen.Count == 0 ? null : Join(trigger, chosen, line.Time, (system, line.Listener, 0)) with { Line = line };
    }

    /// <summary>What a line in a game log tells, or null if it is of no interest. EVE writes these only in English and the client's language.</summary>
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

    /// <summary>An alert about some systems, from the rules that find them near enough.</summary>
    private Alert? Near(
        AlertTrigger trigger, IReadOnlyList<AlertRule> rules, List<SystemId> places, DateTimeOffset time, IReadOnlyCollection<AlertCharacter> online, IReadOnlySet<SystemId>? marked, DateTimeOffset now)
    {
        var chosen = new List<(AlertRule Rule, (SystemId? System, string? Character, int? Jumps) Nearest)>();
        foreach (var rule in rules.Where(rule => rule.IsOn && rule.Trigger == trigger))
        {
            // Of several systems, the marked one is what the alert is about.
            var about = rule.Area == AlertArea.Bookmarks && marked is not null && places.Any(marked.Contains) ? [.. places.Where(marked.Contains)] : places;
            var wanted = online.Where(character => IsFor(rule, character.Name)).ToList();
            var characters = wanted.Where(character => !character.IsMuted).ToList();

            // Not an unknown distance: the player said that nobody there counts.
            if (characters.Count == 0 && wanted.Count > 0 && rule.Area is (AlertArea.Jumps or AlertArea.DangerZone))
            {
                continue;
            }

            var near = Nearest(about, characters);
            if (rule.Area == AlertArea.DangerZone && near.Jumps is not null)
            {
                // Whoever has it in their zone counts, even if somebody without one is nearer.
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

        // Of several rules, the one about a danger zone knows best whom it concerns.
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
