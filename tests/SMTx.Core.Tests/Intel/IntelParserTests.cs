using SMTx.Core.Intel;
using SMTx.Core.Maps;
using SMTx.Core.Ships;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Intel;

/// <summary>All pilots are invented.</summary>
public sealed class IntelParserTests
{
    private static readonly MapData Map = ShippedMap.Load();
    private static readonly SystemNames Names = new(Map);
    private static readonly IntelParser Parser = new(Names, new ShipNames(ShippedMap.LoadShips()));
    private static readonly JumpMap Jumps = new(Map);

    // [system], {gate}, <pilot>, (ship or class), #count, !clear, ~no visual, ?request. A * marks a guess.
    [Theory]
    [InlineData("Jita", "[Jita]")]
    [InlineData("hostiles in jita, going perimeter", "hostiles in [jita], going [perimeter]")]
    [InlineData("the gate is camped", "the gate is camped")] // SMT finds Thebeka and Gateway here
    [InlineData("New Caldari +3", "[New Caldari] #+3")]
    [InlineData("(Jita)", "([Jita])")]
    [InlineData("1DQ1-A nv", "[1DQ1-A] ~nv")]
    [InlineData("1DQ1-A no visual", "[1DQ1-A] ~no visual")]
    [InlineData("1DQ1-A  Example Pilot  Other Example Name", "[1DQ1-A]  <Example Pilot>  <Other Example Name>")]
    [InlineData("Example Pilot  1DQ1-A clr", "<Example Pilot>  [1DQ1-A] !clr")]
    [InlineData("examplepilot  1DQ1-A", "<examplepilot>  [1DQ1-A]")]
    [InlineData("1DQ1-A  Raven Example  Sabre", "[1DQ1-A]  <Raven Example>  (Sabre)")]
    [InlineData("1DQ1-A* Example Pilot sabre", "[1DQ1-A]* Example Pilot (sabre)")] // nothing shows where the name ends
    [InlineData("i think they left  1DQ1-A", "i think they left  [1DQ1-A]")]
    [InlineData("1DQ1-A  coming fast", "[1DQ1-A]  coming fast")]
    [InlineData("Jita 5 neuts", "[Jita] #5 neuts")]
    [InlineData("Jita 5", "[Jita] #5")]
    [InlineData("Jita x5 loki 3x + 2 10+", "[Jita] #x5 (loki) #3x + #2 #10+")]
    [InlineData("3 sabres and an interceptor on Jita gate", "#3 (sabres) and an (interceptor) on {Jita gate}")]
    [InlineData("Caldari Navy Hookbill in Perimeter on the Jita gate", "(Caldari Navy Hookbill) in [Perimeter] on the {Jita gate}")]
    [InlineData("vaga in 1DQ1-A", "(vaga) in [1DQ1-A]")]
    [InlineData("Jita not clear", "[Jita] not clear")]
    [InlineData("nothing in 5min", "nothing in 5min")]
    [InlineData("Jita https://dscan.info/v/1a2b", "[Jita] =https://dscan.info/v/1a2b=")]
    [InlineData("Jita www.example.com/a", "[Jita] =www.example.com/a=")]
    [InlineData("Jita status", "[Jita] ?status")]
    [InlineData("ジタ  ラプター", "[ジタ]  (ラプター)")]
    [InlineData("吉他有3个", "[吉他]有3个")]
    public void Each_part_of_a_message_is_recognised(string text, string expected) => Assert.Equal(expected, Show(Parse(text)));

    [Fact]
    public void The_parts_together_are_the_whole_text()
    {
        var message = Parse("  Example Pilot  1DQ1-A*  +5 (loki)  ");

        Assert.Equal(message.Text, string.Concat(message.Parts.Select(message.TextOf)));
    }

    [Theory]
    [InlineData("1DQ +5", "1DQ1-A")]
    [InlineData("going 1dq", "1DQ1-A")]
    [InlineData("HED camped", "HED-GP")]
    [InlineData("hed camped", "HED-GP")]
    [InlineData("HE camped", null)] // too short
    [InlineData("fat loot", null)] // FAT-6P is not a reason to mark this
    [InlineData("Jit", null)] // not a system code
    public void Short_forms_are_for_null_sec_names_only_and_marked_as_guesses(string text, string? expected)
    {
        var message = Parse(text, "HED-GP");

        var system = message.Parts.Where(part => part.Kind == IntelPartKind.System).ToList();
        Assert.Equal(expected, system.Count == 0 ? null : Map[Assert.Single(system).System!.Value].Name.English);
        Assert.All(system, part => Assert.True(part.IsGuess));
    }

    [Fact]
    public void Of_several_systems_with_the_same_beginning_the_nearest_is_meant()
    {
        Assert.Equal("HD-JVQ", Named("HD-", "HD-JVQ"));
        Assert.Equal("HD-AJ7", Named("HD-", "HD-AJ7"));

        // Without a character nearby, the system cannot be determined.
        Assert.DoesNotContain(Parser.Parse("x", "HD-", default, IntelFilters.Default).Parts, part => part.Kind == IntelPartKind.System);

        static string Named(string text, string near) => Map[Parse(text, near).Parts.Single(part => part.Kind == IntelPartKind.System).System!.Value].Name.English;
    }

    [Fact]
    public void One_system_with_that_beginning_needs_no_character_near_it() =>
        Assert.Equal("HED-GP", Map[Assert.Single(Parser.Parse("Example", "HED camped", default, IntelFilters.Default, _ => null).Parts, part => part.System is not null).System!.Value].Name.English);

    [Fact]
    public void Clear_can_be_a_phrase()
    {
        var message = Parser.Parse("Example", "Jita all quiet", default, IntelFilters.Default with { ClearWords = ["all quiet"] });
        Assert.True(message.Parts[0].IsClear);
    }

    [Theory]
    [InlineData("Jita clear", "Jita")]
    [InlineData("Jita clear.", "Jita")]
    [InlineData("clr Jita Perimeter", "Jita,Perimeter")]
    [InlineData("Jita clear, 3 in Perimeter", "Jita")]
    [InlineData("Jita clear but loki in Perimeter", "Jita")]
    [InlineData("Jita, Perimeter: clear", "Perimeter")]
    [InlineData("Jita, clear", "Jita")]
    [InlineData("Jita nuclear", "")]
    [InlineData("3 sabres in Perimeter, gate clear", "")]
    public void Clear_is_about_the_systems_it_is_said_of(string text, string clear) => Assert.Equal(
        clear, string.Join(",", Parse(text).Parts.Where(part => part.IsClear).Select(part => Map[part.System!.Value].Name.English)));

    [Theory]
    [InlineData("Jita?", true)]
    [InlineData("Jita clear?", true)]
    [InlineData("status Jita", true)]
    [InlineData("Jita status +5", false)]
    [InlineData("loki in Jita?", false)]
    [InlineData("Jita", false)]
    public void A_question_is_not_a_report(string text, bool question) => Assert.Equal(question, Parse(text).IsQuestion);

    [Fact]
    public void Filters_of_the_player_are_whole_words_for_clear_and_parts_for_the_rest()
    {
        var filters = new IntelFilters(["Intel", " "], ["safe", ""], ["o7 "]);

        Assert.True(filters.WantsChannel("My intel channel"));
        Assert.False(filters.WantsChannel("Local"));
        Assert.True(filters.Ignores("Example", "hello o7"));
        Assert.True(Parser.Parse("x", "Jita SAFE", default, filters).Parts[0].IsClear);
        Assert.False(Parser.Parse("x", "Jita clear", default, filters).Has(IntelPartKind.Clear));
    }

    [Fact]
    public void No_name_of_a_system_is_taken_for_something_else()
    {
        foreach (var system in Map.Systems.Where(system => !Map[system.Region].Hidden))
        {
            var part = Assert.Single(Parse(system.Name.English).Parts);
            Assert.True(part.Kind == IntelPartKind.System && Names.Named(system.Name.English).Contains(part.System!.Value), system.Name.English);
        }
    }

    private static IntelMessage Parse(string text, string near = "Jita")
    {
        var distances = Jumps.Within(Names.Find(near)!.Value, 100);
        return Parser.Parse("Example Reporter", text, default, IntelFilters.Default, found => found.Where(distances.ContainsKey).OrderBy(system => distances[system]).Select(system => (SystemId?)system).FirstOrDefault());
    }

    private static string Show(IntelMessage message) => string.Concat(message.Parts.Select(part =>
    {
        string text = message.TextOf(part);
        return part.Kind switch
        {
            IntelPartKind.System => $"[{text}]",
            IntelPartKind.Gate => $"{{{text}}}",
            IntelPartKind.Pilot => $"<{text}>",
            IntelPartKind.Ship or IntelPartKind.ShipClass => $"({text})",
            IntelPartKind.Count => $"#{text}",
            IntelPartKind.Clear => $"!{text}",
            IntelPartKind.NoVisual => $"~{text}",
            IntelPartKind.Request => $"?{text}",
            IntelPartKind.Link => $"={text}=",
            _ => text,
        };
    }));
}
