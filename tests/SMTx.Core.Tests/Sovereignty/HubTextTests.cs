using SMTx.Core.Maps;
using SMTx.Core.Sovereignty;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Sovereignty;

public sealed class HubTextTests
{
    private static readonly SystemNames Names = new(ShippedMap.Load());

    [Fact]
    public void Lists_in_the_form_of_smt_are_read_and_written()
    {
        const string text = "1DH-SX\n1\tMajor Threat Detection Array 2\tOnline\n2\tCynosural Navigation\tOffline\n\n1DQ1-A\n3\tPower Monitoring Division 1\n";
        var found = HubText.Read("Sovereignty Hub " + text.Replace("\n", "\r\n", StringComparison.Ordinal), Names);
        var (first, second) = (Names.Find("1DH-SX")!.Value, Names.Find("1DQ1-A")!.Value);

        Assert.Equal([new(1, "Major Threat Detection Array", 2, true), new HubUpgrade(2, "Cynosural Navigation", 0, false)], found.Systems[first]);
        Assert.Equal([new HubUpgrade(3, "Power Monitoring Division", 1, null)], found.Systems[second]);
        Assert.Equal((0, 0, true), (found.Loose.Length, found.Unknown.Length, found.IsSure));
        Assert.Equal(text, HubText.Write([("1DH-SX", found.Systems[first]), ("1DQ1-A", found.Systems[second])]));
    }

    [Fact]
    public void Upgrades_of_an_unknown_system_go_nowhere()
    {
        var found = HubText.Read("1DQ1-A\n1 Cynosural Suppression Online\nNOWHERE-1\n1 Clone Vat Bay Online", Names);
        Assert.Equal("Cynosural Suppression", Assert.Single(Assert.Single(found.Systems).Value).Name);
        Assert.Equal("NOWHERE-1", Assert.Single(found.Unknown));
        Assert.Empty(found.Loose);
    }

    [Fact]
    public void Upgrades_without_a_name_above_are_kept_apart() =>
        Assert.Equal([new HubUpgrade(1, "Cynosural Suppression", 0, true)], HubText.Read("1\tCynosural Suppression\tonline", Names).Loose);

    [Fact]
    public void A_list_without_states_is_known_by_its_systems() => Assert.True(HubText.Read("1DQ1-A\n1\tCynosural Navigation", Names).IsSure);

    [Theory]
    [InlineData("587\tone\tRifter\t12 km\n587\ttwo\tRifter\t-")]
    [InlineData("Example Pilot\nOther Pilot")]
    [InlineData("3 Rifters in Tama")]
    public void Other_lists_are_not_taken_for_one(string text) => Assert.False(HubText.Read(text, Names).IsSure);
}
