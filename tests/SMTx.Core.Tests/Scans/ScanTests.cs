using SMTx.Core.Scans;

namespace SMTx.Core.Tests.Scans;

public sealed class ScanTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);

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

        // Without probes, the game no longer gives the type, so the known one is kept. It is corrected if the game gives another.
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
}
