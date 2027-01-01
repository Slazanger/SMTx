using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Characters;

/// <summary>Checks <c>data/implants.json</c>, the file that players get.</summary>
public sealed class ImplantDataTests
{
    private static readonly ImplantData Implants = ShippedMap.LoadImplants();

    [Fact]
    public void Every_slot_has_implants_and_every_implant_a_name()
    {
        Assert.All(Enumerable.Range(1, ImplantData.Slots), slot => Assert.Contains(Implants.All, implant => implant.Slot == slot));
        Assert.All(Implants.All, implant => Assert.NotEmpty(implant.Name.English));
        var filter = Implants.Find(new(9899))!;
        Assert.Equal(("Ocular Filter - Basic", 1), (filter.Name.English, filter.Slot));
        Assert.NotEqual(filter.Name.English, filter.Name.In(NameLanguage.Spanish));
    }

    [Fact]
    public void What_is_written_is_read_again()
    {
        using var stream = new MemoryStream();
        Implants.Write(stream);
        stream.Position = 0;
        Assert.Equal(Implants.All.OrderBy(implant => implant.Id.Value), ImplantData.Read(stream).All.OrderBy(implant => implant.Id.Value));
    }
}
