using SMTx.Tests.Shared;

namespace SMTx.Desktop.Tests;

public sealed class ReferenceTests
{
    [Fact]
    public void Desktop_references_only_App()
    {
        Assert.Equal(["SMTx.App"], ProjectFile.Load("SMTx.Desktop").Projects);
    }
}
