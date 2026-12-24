using SMTx.Core.Maps;
using SMTx.Core.Scans;
using SMTx.Core.Ships;

namespace SMTx.Core.Tests.Scans;

public sealed class ScanTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);

    private static readonly ShipKinds Ships = new(new ShipData(new("test", 1),
        [new(new(587), new("Rifter", null), new("Frigate", null), []), new(new(670), new("Capsule", null), new("Capsule", null), []), new(new(17738), new("Machariel", null), new("Battleship", null), [])], []));

    [Fact]
    public void Signatures_are_read_from_the_list_of_the_probe_scanner()
    {
        var lines = SignatureText.Read(
            "ABC-123\tCosmic Signature\tGas Site\tBarren Perimeter Reservoir\t100.0%\t4.21 AU\r\n" +
            "DEF-456\tCosmic Signature\t\t\t0.0%\t12.3 AU\r\n" +
            "GHI-789\tCosmic Anomaly\tCombat Site\tDrone Cluster\t100.0%\t1.00 AU\r\n" +
            "ABC-123\tCosmic Signature\tGas Site\tBarren Perimeter Reservoir\t100.0%\t4.21 AU", out int anomalies);

        Assert.Equal([new("ABC-123", "Gas Site", "Barren Perimeter Reservoir"), new SignatureLine("DEF-456", "", "")], lines);
        Assert.Equal(1, anomalies);
    }

    [Theory]
    [InlineData("QQQ-111\tKosmische Signatur\tWurmloch\tInstabiles Wurmloch\t100,0%\t4,21 AE", 1)]
    [InlineData("QQQ-111\tСкрытый сигнал\tЧервоточина\tНестабильная червоточина\t100,0%\t4,21 а.е.", 1)]
    [InlineData("QQQ-111\t空间信号\t虫洞\t不稳定的虫洞\t100.0%\t4.21 AU", 1)]
    [InlineData("QQQ-111\tКосмическая аномалия\tБоевой район\tЛогово\t100,0%\t4,21 а.е.", 0)]
    [InlineData("1DQ1-A\tCosmic Signature\tWormhole\t\t\t", 0)]
    [InlineData("some other text that was copied\nand more", 0)]
    public void Signatures_are_known_by_their_id_in_every_language(string text, int count) => Assert.Equal(count, SignatureText.Read(text, out _).Length);

    [Theory]
    [InlineData("", SignatureKind.Unknown)]
    [InlineData("Wormhole", SignatureKind.Wormhole)]
    [InlineData("Relic Site", SignatureKind.Relic)]
    [InlineData("Data Site", SignatureKind.Data)]
    [InlineData("Gas Site", SignatureKind.Gas)]
    [InlineData("Ore Site", SignatureKind.Ore)]
    [InlineData("Combat Site", SignatureKind.Combat)]
    [InlineData("Червоточина", SignatureKind.Wormhole)]
    [InlineData("Something new", SignatureKind.Unknown)]
    public void The_kind_comes_from_the_words(string type, SignatureKind kind) => Assert.Equal(kind, SignatureText.KindOf(type));

    [Fact]
    public void A_new_list_fills_in_what_is_known_and_marks_what_is_gone()
    {
        var first = SystemSignatures.Empty.With([new("BBB-222", "", ""), new("AAA-111", "Gas Site", "Vital Core")], Now);
        var second = first.With([new("BBB-222", "Wormhole", "Unstable Wormhole"), new("CCC-333", "", "")], Now.AddMinutes(30));

        Assert.Equal(["AAA-111", "BBB-222", "CCC-333"], second.Signatures.Select(signature => signature.Id));
        Assert.Equal(["AAA-111"], second.Signatures.Where(second.IsGone).Select(signature => signature.Id));
        Assert.Equal((Now, "Wormhole"), (second.Signatures[1].Found, second.Signatures[1].Type));
        Assert.Equal(["BBB-222", "CCC-333"], second.WithoutGone().Signatures.Select(signature => signature.Id));

        // Without probes the game no longer says the type. It is corrected if it says another.
        var third = second.With([new("AAA-111", "", ""), new("BBB-222", "Data Site", ""), new("CCC-333", "", "")], Now.AddHours(1));
        Assert.Equal(["Gas Site", "Data Site", ""], third.Signatures.Select(signature => signature.Type));
        Assert.DoesNotContain(third.Signatures, third.IsGone);
    }

    [Fact]
    public void Signatures_can_be_given_to_others_and_read_again()
    {
        var all = SystemSignatures.Empty.With([new("AAA-111", "Gas Site", "Vital Core"), new("BBB-222", "", "")], Now).Signatures;
        Assert.Equal("AAA-111\tCosmic Signature\tGas Site\tVital Core\t\t\nBBB-222\tCosmic Signature\t\t\t\t", SignatureText.Write(all));
        Assert.Equal([new("AAA-111", "Gas Site", "Vital Core"), new SignatureLine("BBB-222", "", "")], SignatureText.Read(SignatureText.Write(all), out _));
    }

    [Fact]
    public void A_directional_scan_counts_ships_by_their_type_whatever_they_are_called()
    {
        var scan = DirectionalScan.Read(
            "587\tExample's Rifter\tRifter\t12,3 km\r\n587\t++\tRifter\t-\r\n17738\tMach\tMachariel\t1.2 AU\r\n670\tExample's Capsule\tCapsule\t800 m\r\n2502\tTama V - Moon 1\tMoon\t4.5 AU\r\n2502\tTama V - Moon 2\tMoon\t4.6 AU", Ships)!;

        Assert.Equal([("Rifter", 2, 1), ("Machariel", 1, 0)], scan.Ships.Select(ship => (ship.Ship.Name.English, ship.Count, ship.Near)));
        Assert.Equal((3, 1), (scan.ShipCount, scan.Capsules));
        Assert.Equal([new ScannedThing("Moon", 2)], scan.Others);
        Assert.Null(DirectionalScan.Read("Example Pilot\nOther Pilot", Ships));
        Assert.Null(DirectionalScan.Read("ABC-123\tCosmic Signature\tGas Site\tVital Core\t100.0%\t4.21 AU", Ships));
    }

    [Theory]
    [InlineData("Example Pilot\r\nOther Pilot\r\nexample pilot\r\n", 2)]
    [InlineData("O'Example II\nMr-Dash\nЧужой Пилот", 3)]
    [InlineData("OnlyOne", 0)]
    [InlineData("correct horse battery staple\nOther Pilot", 0)]
    [InlineData("https://example.com/secret\nOther Pilot", 0)]
    [InlineData("P@ssw0rd!\nOther Pilot", 0)]
    [InlineData("", 0)]
    public void Only_a_list_of_names_is_taken_for_one(string text, int count) => Assert.Equal(count, LocalList.Read(text).Length);

    [Fact]
    public void A_cyno_pilot_flies_with_fleets_and_loses_such_ships_again_and_again()
    {
        var pilot = PilotRecord.None with { Losses = 8, CynoLosses = 2, Gang = 75, SoloKills = 5 };
        Assert.True(pilot.MayLightCyno);
        Assert.False((pilot with { CynoLosses = 1 }).MayLightCyno);
        Assert.False((pilot with { Losses = 4 }).MayLightCyno);
        Assert.False((pilot with { Gang = 74 }).MayLightCyno);
        Assert.False((pilot with { SoloKills = 6 }).MayLightCyno);
    }

    [Theory]
    [InlineData(0, 0, 0, 0, 0, ThreatLevel.Low)]
    [InlineData(1, 0, 0, 1e9, 9, ThreatLevel.Low)] // one lucky kill
    [InlineData(20, 10, 4, 2e9, 24, ThreatLevel.Low)]
    [InlineData(60, 20, 10, 1e10, 44, ThreatLevel.Medium)]
    [InlineData(150, 30, 1, 1e11, 71, ThreatLevel.High)]
    [InlineData(5000, 10, 900, 1e12, 99, ThreatLevel.High)]
    public void The_threat_counts_how_much_somebody_destroyed(int kills, int losses, int solo, double destroyed, int threat, ThreatLevel level)
    {
        var pilot = PilotRecord.None with { Kills = kills, Losses = losses, SoloKills = solo, Destroyed = destroyed };
        Assert.Equal((threat, level), (pilot.Threat, pilot.Level));
    }

    [Theory]
    [InlineData(5, 4, 100, 0, 0, FightStyle.Unknown)]
    [InlineData(50, 4, 90, 10, 2, FightStyle.Fleet)]
    [InlineData(50, 4, 50, 50, 25, FightStyle.Alone)]
    [InlineData(50, 4, 60, 30, 9, FightStyle.Mixed)]
    public void How_a_pilot_fights_comes_from_who_was_with_them(int kills, int losses, int gang, int alone, int solo, FightStyle style) =>
        Assert.Equal(style, (PilotRecord.None with { Kills = kills, Losses = losses, Gang = gang, Alone = alone, SoloKills = solo }).Style);

    [Fact]
    public void The_busy_hours_are_those_near_the_best_one()
    {
        var pilot = PilotRecord.None with { Hours = [.. Enumerable.Range(0, 24).Select(hour => hour == 18 ? 6 : hour == 19 ? 10 : hour == 20 ? 5 : 0)] };
        Assert.Equal(19, pilot.BusiestHour);
        Assert.True(pilot.IsBusyAt(Now));
        Assert.False(pilot.IsBusyAt(Now.AddHours(2)));
        Assert.False(PilotRecord.None.IsBusyAt(Now));
    }
}
