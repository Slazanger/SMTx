using SMTx.Core.Maps;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Maps;

public sealed class MapSearchTests
{
    private static readonly MapData Data = ShippedMap.Load();
    private static readonly MapSearch Search = new(Data);

    [Theory]
    [InlineData("jita", "Jita")]
    [InlineData(" JITA ", "Jita")]
    [InlineData("吉他", "Jita")]
    [InlineData("ジタ", "Jita")]
    [InlineData("ｼﾞﾀ", "Jita")]
    [InlineData("じた", "Jita")]
    [InlineData("지타", "Jita")]
    [InlineData("почвень", "Pochven")]
    [InlineData("la flèche", "The Spire")]
    [InlineData("nuevo ed", "New Eden")]
    [InlineData("leumund", "Repute")]
    [InlineData("the forge", "The Forge")]
    [InlineData("forge", "The Forge")]
    [InlineData("kimo", "Kimotoro")]
    [InlineData("1dq", "1DQ1-A")]
    public void The_best_match_is_first(string text, string expected) => Assert.Equal(expected, Search.Find(text, 10)[0].Name.English);

    [Fact]
    public void Names_that_start_with_the_text_come_before_names_that_only_contain_it()
    {
        var names = Search.Find("ama", 200).Select(place => place.Name.English).ToList();

        Assert.Contains(names, name => !name.StartsWith("Ama", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(names.TakeWhile(name => name.StartsWith("Ama", StringComparison.OrdinalIgnoreCase)).Count(),
            names.Count(name => name.StartsWith("Ama", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Nothing_and_hidden_regions_find_nothing()
    {
        Assert.Empty(Search.Find("  ", 10));
        Assert.Empty(Search.Find("no such place", 10));
        Assert.Empty(Search.Find("UUA-F4", 10)); // not open to players
        Assert.Equal(5, Search.Find("a", 5).Count);
    }

    [Fact]
    public void Links_use_the_forms_other_sites_and_the_game_expect()
    {
        var jita = Data[new SystemId(30000142)];
        var prime = Data.Systems.Single(s => s.Name.English == "Tash-Murkon Prime");

        Assert.Equal("https://evemaps.dotlan.net/map/The_Forge/Jita", SystemLinks.Dotlan(jita, Data[jita.Region]).AbsoluteUri);
        Assert.Equal("https://evemaps.dotlan.net/map/Tash-Murkon/Tash-Murkon_Prime", SystemLinks.Dotlan(prime, Data[prime.Region]).AbsoluteUri);
        Assert.Equal("https://zkillboard.com/system/30000142/", SystemLinks.ZKillboard(jita.Id).AbsoluteUri);
        Assert.Equal("<url=showinfo:5//30000142>Jita</url>", SystemLinks.InGame(jita));
    }

    [Fact]
    public void Shipped_data_has_what_the_details_show()
    {
        var jita = Data[new SystemId(30000142)];

        Assert.Equal(["Ikuchi", "Maurasi", "Muvolailen", "New Caldari", "Niyabainen", "Perimeter", "Sobaseki"], Data.NeighboursOf(jita.Id).Select(s => s.Name.English));
        Assert.Equal("Caldari State", Data[jita.Region].Faction?.English);
        Assert.InRange(jita.RadiusAu, 1, 200);
        Assert.Equal("The Syndicate", Data.Regions.Single(r => r.Name.English == "Syndicate").Faction?.English); // corrected by hand
    }
}
