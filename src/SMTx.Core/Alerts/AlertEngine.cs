using SMTx.Core.ClientLogs;
using SMTx.Core.Intel;
using SMTx.Core.Maps;

namespace SMTx.Core.Alerts;

/// <summary>Something the player should know now.</summary>
/// <param name="Actions">What to do, from every rule that wanted this alert.</param>
/// <param name="System">Where it is, if that is known.</param>
/// <param name="Character">The character it happened to, or the nearest one to a report.</param>
/// <param name="Jumps">How far away it is from that character.</param>
/// <param name="Report">For reports.</param>
/// <param name="Line">For what a game log said.</param>
public sealed record Alert(
    AlertTrigger Trigger, AlertActions Actions, string Sound, DateTimeOffset Time, SystemId? System, string? Character, int? Jumps, IntelReport? Report = null, GameLine? Line = null);

/// <summary>A character, as far as alerts are concerned.</summary>
/// <param name="JumpsTo">How far it is to a system, or null if there is no way.</param>
/// <param name="DangerJumps">Null if the danger zone is off.</param>
public sealed record AlertCharacter(string Name, SystemId? System, int? DangerJumps, Func<SystemId, int?> JumpsTo);

/// <summary>Decides which news are worth an alert. Remembers only when it last did. Not safe for several threads.</summary>
public sealed class AlertEngine
{
    private const string Decloaked = "Your cloak deactivates due to ", PulseFromObservatory = "cloak deactivates due to a pulse from a Mobile Observatory";

    private readonly Dictionary<(string Rule, string Subject), DateTimeOffset> _last = [];

    /// <summary>What a new report, or a new message in one, means. Null for nothing.</summary>
    public Alert? On(IntelReport report, IReadOnlyList<AlertRule> rules, IReadOnlyCollection<AlertCharacter> online, DateTimeOffset now)
    {
        if (report.IsOld || report.Latest.IsQuestion || report.IsClear)
        {
            return null;
        }

        var places = report.Places.Where(place => !place.IsClear).Select(place => place.System!.Value).ToList();
        var chosen = new List<(AlertRule Rule, (SystemId? System, string? Character, int? Jumps) Nearest)>();
        foreach (var rule in rules)
        {
            if (!rule.IsOn || rule.Trigger != AlertTrigger.Report || !HasText(rule, report.Sender, report.Latest.Text))
            {
                continue;
            }

            var characters = online.Where(character => IsFor(rule, character.Name)).ToList();
            var near = Nearest(places, characters);
            bool isNear = rule.Area switch
            {
                AlertArea.Jumps => near.Jumps is { } jumps ? jumps <= rule.Jumps : rule.AlsoUnknown,
                AlertArea.DangerZone => near.Jumps is null ? rule.AlsoUnknown
                    : characters.Any(character => character.DangerJumps is { } reach && places.Any(place => character.JumpsTo(place) <= reach)),
                _ => true,
            };
            if (isNear && IsTimeFor(rule, places.Count > 0 ? string.Join(',', places) : "", now))
            {
                chosen.Add((rule, near));
            }
        }

        return chosen.Count == 0 ? null : Join(AlertTrigger.Report, [.. chosen.Select(choice => choice.Rule)], report.Time, chosen[0].Nearest) with { Report = report };
    }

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

    private static bool HasText(AlertRule rule, string from, string text) =>
        rule.Texts is null || rule.Texts.All(string.IsNullOrWhiteSpace) || IntelFilters.Matches(rule.Texts, text) || IntelFilters.Matches(rule.Texts, from);

    private static bool IsFor(AlertRule rule, string character) => rule.Characters is not { Count: > 0 } wanted || wanted.Contains(character);

    private static (SystemId? System, string? Character, int? Jumps) Nearest(List<SystemId> places, List<AlertCharacter> characters)
    {
        (SystemId? System, string? Character, int? Jumps) best = (places.Count > 0 ? places[0] : null, null, null);
        foreach (var character in characters)
        {
            foreach (var place in places)
            {
                if (character.JumpsTo(place) is { } jumps && !(best.Jumps <= jumps))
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
