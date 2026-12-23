using SMTx.Core.ClientLogs;
using SMTx.Core.Intel;
using SMTx.Core.Maps;
using SMTx.Core.Ships;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Intel;

public sealed class IntelLogTests
{
    private static readonly SystemId Jita = new(30000142), Perimeter = new(30000144);
    private static readonly IntelParser Parser = new(new SystemNames(ShippedMap.Load()), new ShipNames(ShippedMap.LoadShips()));
    private readonly IntelLog _log = new(Parser);
    private DateTimeOffset _now = new(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void The_same_line_from_two_clients_is_one_report_but_two_players_are_two()
    {
        Assert.NotNull(Say("Jita +3"));
        Assert.Null(Say("Jita +3", listener: "Second Example"));
        Assert.Null(Say("Jita +3", channel: "Other Intel"));
        Assert.NotNull(Say("Jita +3", sender: "Example Two"));
        _now += TimeSpan.FromSeconds(6);
        Assert.NotNull(Say("Jita +3"));
        Assert.Equal(3, _log.State.Reports.Length);
    }

    [Fact]
    public void An_earlier_moment_knows_only_what_was_said_until_then()
    {
        var start = _now;
        Say("Jita  Example Hostile");
        _now += TimeSpan.FromSeconds(20);
        Say("+4 in sabres");
        _now += TimeSpan.FromMinutes(5);
        Say("Jita clear");

        Assert.Empty(_log.State.At(start.AddSeconds(-1)).Reports);
        Assert.Equal((null, false), At(start));
        Assert.Equal((5, false), At(start.AddSeconds(20)));
        Assert.Equal((null, true), At(_now));

        (int? Hostiles, bool IsClear) At(DateTimeOffset moment) => _log.State.At(moment).Systems.Single() is var system ? (system.Hostiles, system.IsClear) : default;
    }

    [Fact]
    public void More_from_the_same_player_adds_to_the_report()
    {
        var first = Say("Jita  Example Hostile")!;
        _now += TimeSpan.FromSeconds(20);
        var second = Say("+4 in sabres")!;

        Assert.Equal(first.Id, second.Id);
        var report = Assert.Single(_log.State.Reports);
        Assert.Equal((5, _now), (report.Hostiles, report.Time));
        Assert.Equal(Jita, Assert.Single(_log.State.Systems).System);

        Assert.NotEqual(first.Id, Say("2 sabres", sender: "Example Two")!.Id);
        Assert.NotEqual(first.Id, Say("Perimeter nv")!.Id);
        _now += TimeSpan.FromSeconds(61);
        Assert.NotEqual(first.Id, Say("+9")!.Id);
    }

    [Fact]
    public void A_system_named_after_the_hostiles_belongs_to_them()
    {
        Say("3 sabres");
        Say("Jita");

        var report = Assert.Single(_log.State.Reports);
        Assert.Equal((Jita, 3), (Assert.Single(report.Places).System!.Value, report.Hostiles));
    }

    [Fact]
    public void Clear_replaces_what_was_reported_before_and_a_new_report_replaces_clear()
    {
        Say("Jita +3");
        Say("Perimeter +1");
        _now += TimeSpan.FromSeconds(30);
        Say("Jita clear", sender: "Example Two");
        Assert.True(Of(Jita).IsClear);
        Assert.False(Of(Perimeter).IsClear);

        _now += TimeSpan.FromSeconds(30);
        Say("Jita x2", sender: "Example Two");
        Assert.Equal((false, 2), (Of(Jita).IsClear, Of(Jita).Hostiles));
    }

    [Fact]
    public void Clear_alone_is_about_the_report_before_it()
    {
        Say("Jita +3");
        var report = Say("clear")!;

        Assert.True(report.IsClear);
        Assert.True(Of(Jita).IsClear);
    }

    [Theory]
    [InlineData("+3 sabres")]
    [InlineData("loki on Perimeter gate")]
    public void Hostiles_after_clear_are_news(string text)
    {
        var clear = Say("Jita clear")!;
        var hostiles = Say(text)!;

        Assert.NotEqual(clear.Id, hostiles.Id);
        Assert.False(hostiles.IsClear);
        Assert.NotNull(hostiles.Hostiles);
    }

    [Fact]
    public void Filters_also_match_the_sender()
    {
        Assert.Null(_log.Add(Line("Jita +5", "Example Spammer", "Intel", "A"), IntelFilters.Default with { Ignored = ["spammer"] }));
    }

    [Theory]
    [InlineData("Intel_ North", "Intel: North")]
    [InlineData("Intel: North", "Intel: North")]
    [InlineData("int", "Example Intel")]
    public void Channels_match_by_their_own_name_and_that_of_their_log(string filter, string channel) =>
        Assert.True((IntelFilters.Default with { Channels = [filter] }).WantsChannel(channel));

    [Fact]
    public void Questions_are_kept_but_mark_nothing()
    {
        var question = Say("Jita clear?")!;

        Assert.True(question.IsQuestion);
        Assert.Empty(_log.State.Systems);
        Assert.NotEqual(question.Id, Say("clear")!.Id);
    }

    [Fact]
    public void A_gate_only_marks_its_system_if_no_other_is_named()
    {
        Say("loki in Perimeter on Jita gate");
        Assert.Equal([Perimeter], _log.State.Systems.Select(system => system.System));
        Say("loki on Jita gate", sender: "Example Two");
        Assert.Contains(_log.State.Systems, system => system.System == Jita);
    }

    [Fact]
    public void Reports_are_forgotten_after_an_hour_and_ignored_ones_never_kept()
    {
        Assert.Null(_log.Add(Line("Jita hello", "Example One", "Intel", "A"), IntelFilters.Default with { Ignored = ["HELLO"] }));
        Say("Jita");
        Assert.False(_log.Forget(_now + TimeSpan.FromMinutes(59)));
        Assert.True(_log.Forget(_now + TimeSpan.FromMinutes(61)));
        Assert.Empty(_log.State.Reports);
    }

    private SystemIntel Of(SystemId system) => _log.State.Systems.Single(intel => intel.System == system);

    private IntelReport? Say(string text, string sender = "Example One", string channel = "Intel", string listener = "Example Listener") =>
        _log.Add(Line(text, sender, channel, listener), IntelFilters.Default);

    private ChatLine Line(string text, string sender, string channel, string listener) => new(listener, null, _now, false, channel, sender, text, _now);
}
