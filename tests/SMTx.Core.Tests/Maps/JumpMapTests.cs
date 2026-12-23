using SMTx.Core.Maps;
using SMTx.Tests.Shared;

namespace SMTx.Core.Tests.Maps;

public sealed class JumpMapTests
{
    private static readonly SystemId Jita = new(30000142), Perimeter = new(30000144), Zarzakh = new(30100000), Turnur = new(30002086);
    private static readonly MapData Map = ShippedMap.Load();
    private static readonly JumpMap Jumps = new(Map);

    [Fact]
    public void Counts_gates_and_includes_the_start()
    {
        var near = Jumps.Within(Jita, 1);

        Assert.Equal(8, near.Count);
        Assert.Equal((0, 1), (near[Jita], near[Perimeter]));
        Assert.Single(Jumps.Within(Jita, 0));
    }

    [Fact]
    public void Nobody_passes_through_Zarzakh()
    {
        Assert.Equal(1, Jumps.Within(Turnur, 1)[Zarzakh]);
        Assert.Equal(5, Jumps.Within(Zarzakh, 1).Count);
        Assert.DoesNotContain(Jumps.Within(Turnur, 2).Keys, system => system != Turnur && system != Zarzakh && Map.Gates.Contains(new Gate(system, Zarzakh)));
    }

    [Fact]
    public void A_system_that_is_not_on_the_map_is_alone() => Assert.Single(Jumps.Within(new SystemId(31000001), 5));
}
