using System.Collections.Frozen;
using System.Collections.Immutable;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Routes;
using SMTx.Core.Sovereignty;
using SMTx.Tests.Shared;
using static SMTx.Core.Tests.Routes.SmtRoutes;

namespace SMTx.Core.Tests.Routes;

public sealed class JumpBridgeTests
{
    private const long First = 1040000000001, Second = 1040000000002;
    private static readonly MapData Map = ShippedMap.Load();
    private static readonly SystemNames Names = new(Map);
    private static readonly SystemId Delve = Id("1DQ1-A"), Next = Id("T5ZI-S"), Star = Id("Old Man Star"), Hed = Id("HED-GP");

    [Fact]
    public void Reads_every_form_that_players_pass_around()
    {
        var ends = JumpBridges.Read(
            $"""
            # Delve
            {First} 1DQ1-A --> T5ZI-S
            0 T5ZI-S --> 1DQ1-A

            Bridges: <url=showinfo:35841//{Second}>Old Man Star » HED-GP - Example Gate</url> <url=showinfo:35841//5>HED-GP » Old Man Star - It - Works</url>
              1dq1-a » T5ZI-S - no ID here
            {First} 1DQ1-A --> Nowhere
            Just a sentence.
            <url=showinfo:5//30004759>1DQ1-A</url>
            """, Names, out int unread);

        Assert.Equal([new(Star, Hed, Second), new(Hed, Star, 5), new(Delve, Next, First), new(Next, Delve, null), new(Delve, Next, null)], ends);
        Assert.Equal(1, unread);
        Assert.Empty(JumpBridges.Read("", Names, out _));
    }

    [Fact]
    public void Two_ends_are_one_bridge_and_nothing_known_is_lost()
    {
        ImmutableArray<JumpBridge> bridges = [];
        bridges = bridges.With(new(Delve, Next, null)).With(new(Next, Delve, Second)).With(new(Delve, Next, First)).With(new(Delve, Next, null));
        Assert.Equal(new JumpBridge(Delve, Next, First, Second), Assert.Single(bridges));

        // A bridge that is turned off stays off until it leads somewhere else.
        bridges = [bridges[0] with { IsOff = true }];
        Assert.Equal(bridges, bridges.With(new(Next, Delve, Second)));
        Assert.Empty(bridges.Links());
        bridges = bridges.With(new(Delve, Hed, First));
        Assert.Equal(new JumpBridge(Delve, Hed, First), Assert.Single(bridges));
        Assert.Equal([new(Delve, Hed, LinkKind.Ansiblex, First), new(Hed, Delve, LinkKind.Ansiblex)], bridges.Links());
    }

    [Fact]
    public void A_bridge_is_only_for_the_alliance_that_holds_the_system_the_jump_starts_in()
    {
        AllianceId ours = new(99000001), theirs = new(99000002);
        var holders = new SovereigntyMap(default, new[] { new SystemClaim(Delve, ours), new SystemClaim(Next, theirs), new SystemClaim(Star, Faction: new(500004)) }.ToFrozenDictionary(claim => claim.System));
        var rights = new BridgeRights(new Affiliation(new(98000001), ours), holders);
        Assert.Equal([BridgeAccess.Allowed, BridgeAccess.Refused, BridgeAccess.Refused, BridgeAccess.Refused], new[] { Delve, Next, Star, Hed }.Select(rights.From));

        ImmutableArray<JumpBridge> bridges = [new(Delve, Next, First, Second), new(Star, Hed)];
        Assert.Equal([new TravelLink(Delve, Next, LinkKind.Ansiblex, First)], bridges.Links(rights));
        Assert.Equal([false, true], bridges.Select(rights.Refuses));

        // A character without an alliance cannot use any bridge, even before it is known who holds which system.
        Assert.Empty(bridges.Links(new BridgeRights(new Affiliation(new(98000001), null), null)));

        // Bridges with unknown access are used.
        foreach (var unknown in new[] { BridgeRights.Unknown, rights with { Pilot = null }, rights with { Holders = null } })
        {
            Assert.Equal((BridgeAccess.Unknown, 4), (unknown.From(Delve), bridges.Links(unknown).Count()));
        }
    }

    [Fact]
    public void What_is_written_can_be_read_again()
    {
        ImmutableArray<JumpBridge> bridges = [new(Delve, Next, First, Second), new(Star, Hed)];
        string text = JumpBridges.Write(bridges, Map);
        Assert.Contains($"# Delve\n{First} 1DQ1-A --> T5ZI-S\n", text, StringComparison.Ordinal);
        var again = JumpBridges.Read(text, Names, out int unread).Aggregate(ImmutableArray<JumpBridge>.Empty, (all, end) => all.With(end));
        Assert.Equal((2, 0), (again.Length, unread));
        Assert.Contains(again, bridge => bridge.IsComplete && bridge.Touches(Delve));
        Assert.Contains(again, bridge => !bridge.IsComplete && bridge.Touches(Star));
    }

    [Fact]
    public void Only_names_of_jump_bridges_count()
    {
        Assert.Equal((Delve, Next), JumpBridges.OfName("1DQ1-A » T5ZI-S - Example", Names));
        Assert.Null(JumpBridges.OfName("1DQ1-A - Keepstar", Names));
        Assert.Null(JumpBridges.OfName("1DQ1-A » 1DQ1-A - Example", Names));
    }
}
