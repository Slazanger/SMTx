using System.Text;
using SMTx.Core.Maps;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Maps;

/// <summary>In a browser, names are normalised by our own code, which has to give the same result as the Unicode rules.</summary>
public sealed class TextWidthTests
{
    [Fact]
    public void Every_name_is_folded_as_Unicode_does_it()
    {
        foreach (var system in ShippedMap.Load().Systems)
        {
            foreach (string name in Enum.GetValues<NameLanguage>().Select(language => system.Name.In(language)))
            {
                Assert.Equal(name.Normalize(NormalizationForm.FormKC), TextWidth.FoldByHand(name));
            }
        }
    }

    [Theory]
    [InlineData("ＪＩＴＡ　１－２＊", "JITA 1-2*")]
    [InlineData("ｼﾞﾀ ﾍﾟﾘﾒｰﾀｰ", "ジタ ペリメーター")]
    [InlineData("Jita", "Jita")]
    public void Both_widths_are_one(string typed, string meant) =>
        Assert.Equal((meant, meant), (TextWidth.FoldByHand(typed), TextWidth.Fold(typed)));
}
