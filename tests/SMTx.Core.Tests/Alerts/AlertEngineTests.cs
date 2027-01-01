using SMTx.Core.Alerts;
using SMTx.Core.ClientLogs;
using SMTx.Core.Intel;
using SMTx.Core.Kills;
using SMTx.Core.Maps;
using SMTx.Core.Ships;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Alerts;

public sealed class AlertEngineTests
{
    private const string Pilot = "Example Capsuleer", Other = "Second Example";
    private static readonly SystemId Jita = new(30000142), Perimeter = new(30000144), Amarr = new(30002187);
    private static readonly MapData Map = ShippedMap.Load();
    private static readonly JumpMap Jumps = new(Map);
    private readonly IntelLog _log = new(new IntelParser(new SystemNames(Map), new ShipNames(ShippedMap.LoadShips())));
    private readonly AlertEngine _engine = new();
    private DateTimeOffset _now = new(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);
    private List<AlertCharacter> _online = [At(Pilot, Jita)];

    [Fact]
    public void Every_report_alerts_at_first_even_if_no_system_was_recognised()
    {
        Assert.Equal((Perimeter, Pilot, 1, AlertActions.Sound), Hear("Perimeter +3") is { } near ? (near.System!.Value, near.Character, near.Jumps, near.Actions) : default);
        Assert.Equal((null, null, null), Hear("many sabres here") is { } unknown ? (unknown.System, unknown.Character, unknown.Jumps) : default);
        Assert.NotNull(Hear("Amarr loki"));
    }

    [Theory]
    [InlineData("Jita?")]
    [InlineData("status Jita")]
    [InlineData("Jita clear")]
    public void Questions_and_clear_do_not(string text) => Assert.Null(Hear(text));

    [Fact]
    public void What_was_said_before_the_start_does_not() => Assert.Null(Hear("Jita +3", old: true));

    [Fact]
    public void The_same_system_does_not_repeat_at_once_but_another_does()
    {
        Assert.NotNull(Hear("Jita +3"));
        _now += TimeSpan.FromSeconds(2);
        Assert.Null(Hear("Jita sabre"));
        Assert.NotNull(Hear("Perimeter +1"));
        _now += TimeSpan.FromSeconds(4);
        Assert.NotNull(Hear("Jita loki"));
    }

    [Fact]
    public void Kills_alert_by_the_same_areas_as_reports()
    {
        AlertRule near = new("near", AlertTrigger.Kill, Area: AlertArea.Jumps, Jumps: 1, AlsoUnknown: false), marked = new("marked", AlertTrigger.Kill, Area: AlertArea.Bookmarks);
        Assert.Equal((Perimeter, 1), On(Perimeter, near) is { } alert ? (alert.System!.Value, alert.Jumps!.Value) : default);
        Assert.Null(On(Perimeter, near)); // too soon
        Assert.Null(On(Amarr, near));
        Assert.NotNull(On(Amarr, marked));
        Assert.Null(On(Jita, marked));
        Assert.Null(On(Jita, near, minutesAgo: 11));
        Assert.Null(On(Jita, near, traits: KillTraits.Npc));
        Assert.Null(On(Jita, new AlertRule("report", AlertTrigger.Report)));

        Alert? On(SystemId system, AlertRule rule, double minutesAgo = 0, KillTraits traits = KillTraits.None) => _engine.On(
            new Kill(1, _now.AddMinutes(-minutesAgo), system, null, new KillParty(null, null, null, null, null), null, [], 1, 1, traits), [rule], _online, _now, new HashSet<SystemId> { Amarr });
    }

    [Fact]
    public void A_rule_can_be_for_what_is_near()
    {
        var near = AlertRule.Defaults[0] with { Area = AlertArea.Jumps, Jumps = 1 };
        Assert.NotNull(Hear("Perimeter +3", near));
        Assert.Null(Hear("Amarr +3", near));
        Assert.NotNull(Hear("Amarr, Jita +3", near)); // one of them is near
        Assert.NotNull(Hear("lots of sabres", near));
        Assert.Null(Hear("lots of lokis", near with { AlsoUnknown = false }));
        _online = [];
        Assert.NotNull(Hear("Amarr +4", near)); // the distance is unknown, so an unnecessary alert is better than none
    }

    [Fact]
    public void The_danger_zone_of_each_character_counts()
    {
        var zone = AlertRule.Defaults[0] with { Area = AlertArea.DangerZone };
        _online = [At(Pilot, Jita), At(Other, Amarr, danger: 2)];
        Assert.Null(Hear("Perimeter +3", zone));
        Assert.NotNull(Hear("Amarr +3", zone));
        Assert.Null(Hear("Amarr +5", zone with { Characters = [Pilot] }));
    }

    [Fact]
    public void A_rule_can_be_for_some_texts_and_blank_ones_do_not_count()
    {
        var titans = AlertRule.Defaults[0] with { Texts = ["TITAN", " "] };
        Assert.NotNull(Hear("Jita titan bridge up", titans));
        Assert.Null(Hear("Jita sabre", titans));
        Assert.NotNull(Hear("Perimeter sabre", titans with { Texts = ["", " "] }));
    }

    [Fact]
    public void Several_rules_make_one_alert_that_does_all_they_want()
    {
        var alert = Hear("Jita +3", AlertRule.Defaults[0] with { Actions = AlertActions.Speech, Sound = "ping" }, new AlertRule("mine", AlertTrigger.Report, Actions: AlertActions.Sound | AlertActions.Flash, Sound: "alarm"));
        Assert.Equal((AlertActions.Speech | AlertActions.Sound | AlertActions.Flash, "alarm"), (alert!.Actions, alert.Sound));
        Assert.Null(Hear("Jita +4", AlertRule.Defaults[0] with { IsOn = false }));
    }

    [Theory]
    [InlineData("Your cloak deactivates due to a pulse from a Mobile Observatory deployed by Example.", AlertTrigger.DecloakedByObservatory)]
    [InlineData("Your cloak deactivates due to proximity to a nearby Stargate.", AlertTrigger.DecloakedByGate)]
    [InlineData("Your cloak deactivates due to proximity to a nearby Asteroid.", AlertTrigger.Decloaked)]
    [InlineData("Your cloak deactivates due to a pulse from a Dazh Liminality Locus.", AlertTrigger.Decloaked)]
    [InlineData("Ship stopping", null)]
    public void Decloaking_is_recognised(string text, AlertTrigger? trigger) => Assert.Equal(trigger, AlertEngine.TriggerOf(Line("notify", text)));

    [Fact]
    public void A_fight_alerts_once_until_it_has_been_quiet_for_a_while()
    {
        var attack = AlertRule.Defaults.Single(rule => rule.Trigger == AlertTrigger.UnderAttack);
        Assert.False(attack.IsOn);
        attack = attack with { IsOn = true, QuietSeconds = 60 };

        Assert.Null(Happen(Line("combat", "12 to Example Hostile"), attack));
        Assert.Equal((Pilot, Jita), Happen(Hit(), attack) is { } alert ? (alert.Character, alert.System!.Value) : default);
        for (int i = 0; i < 10; i++)
        {
            _now += TimeSpan.FromSeconds(30);
            Assert.Null(Happen(Hit(), attack));
        }

        Assert.NotNull(Happen(Hit() with { Listener = Other }, attack));
        _now += TimeSpan.FromSeconds(61);
        Assert.NotNull(Happen(Hit(), attack));

        GameLine Hit() => Line("combat", "57 from Example Hostile - Hits") with { Incoming = true };
    }

    [Fact]
    public void A_danger_zone_alert_names_whose_zone_it_is()
    {
        var zone = AlertRule.Defaults[0] with { Id = "zone", Area = AlertArea.DangerZone };
        _online = [At(Other, Jita), At(Pilot, Perimeter, danger: 5)]; // the nearer character has no danger zone
        Assert.Equal((Pilot, 1), Hear("Jita +3", zone) is { } one ? (one.Character, one.Jumps!.Value) : default);

        // Also when combined with a rule that does not need a danger zone.
        Assert.Equal(Pilot, Hear("Jita +4", AlertRule.Defaults[0], zone with { Id = "second" })?.Character);
        Assert.Equal(Other, Hear("Jita +5", AlertRule.Defaults[0] with { Id = "any" })?.Character);

        // Of two danger zones, the nearer one that includes the system wins. A zone that is too small does not count.
        _online = [At(Other, Perimeter, danger: 0), At(Pilot, Amarr, danger: 100)];
        Assert.Equal(Pilot, Hear("Jita +6", zone with { Id = "third" })?.Character);
        _online = [At(Other, Perimeter, danger: 1), At(Pilot, Amarr, danger: 100)];
        Assert.Equal(Other, Hear("Jita +7", zone with { Id = "fourth" })?.Character);
    }

    [Fact]
    public void Nothing_near_a_muted_character_alerts_unless_the_distance_does_not_matter()
    {
        var near = AlertRule.Defaults[0] with { Area = AlertArea.Jumps, Jumps = 1 };
        _online = [At(Pilot, Jita) with { IsMuted = true }, At(Other, Amarr)];
        Assert.Null(Hear("Perimeter +3", near));
        Assert.Equal(Other, Hear("Amarr +3", near)?.Character);
        Assert.Equal(Other, Hear("Perimeter +2")?.Character); // at any distance, but not for the muted character

        // No character is left, which is not the same as an unknown distance.
        _online = [At(Pilot, Jita, danger: 5) with { IsMuted = true }];
        Assert.Null(Hear("Jita +3", near with { AlsoUnknown = true }));
        Assert.Null(Hear("Jita +4", near with { Area = AlertArea.DangerZone, AlsoUnknown = true }));
        _online = [];
        Assert.NotNull(Hear("Jita +5", near with { AlsoUnknown = true }));
    }

    private static AlertCharacter At(string name, SystemId system, int? danger = null)
    {
        var distances = Jumps.Within(system, 1000);
        return new(name, system, danger, place => distances.TryGetValue(place, out int jumps) ? jumps : null);
    }

    private GameLine Line(string kind, string text) => new(Pilot, null, _now, false, kind, text, false);

    private Alert? Happen(GameLine line, params AlertRule[] rules) => _engine.On(line, rules, Jita, _now);

    private Alert? Hear(string text, params AlertRule[] rules) => Hear(text, false, rules);

    private Alert? Hear(string text, bool old, params AlertRule[] rules)
    {
        var report = _log.Add(new ChatLine("A", null, _now, old, "Intel", $"Example {text}", text, _now), IntelFilters.Default)!;
        return _engine.On(report, rules.Length > 0 ? rules : AlertRule.Defaults, _online, _now);
    }
}
