using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Core.Sovereignty;

namespace SMTx.Core.Tests.Sovereignty;

public class CampaignTests
{
    [Theory]
    [InlineData(0.6, 0.4, 9, 6)]
    [InlineData(0.49, 0.51, 7, 8)] // exactly seven, although 0.49 / 0.07 comes out slightly higher
    [InlineData(1.0, 0.0, 15, 0)]
    [InlineData(0.6, null, 9, 6)]
    [InlineData(null, null, null, null)]
    public void Each_node_moves_a_part_of_the_score(double? defender, double? attacker, int? toWin, int? toDefend)
    {
        var campaign = new Campaign(1, new SystemId(30000142), default, CampaignKind.Other, default, new AllianceId(99000001), defender, attacker);
        Assert.Equal((toWin, toDefend), (campaign.NodesToWin, campaign.NodesToDefend));
    }
}
