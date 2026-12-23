using SMTx.Tests.Shared;

namespace SMTx.Map.Tests;

public sealed class ReferenceTests
{
    [Fact]
    public void Map_references_only_Core_and_SkiaSharp()
    {
        var project = ProjectFile.Load("SMTx.Map");

        Assert.Equal(["SMTx.Core"], project.Projects);
        Assert.Equal(["SkiaSharp"], project.Packages);
    }
}
