using SMTx.Tests.Shared;

namespace SMTx.Core.Tests;

public sealed class ReferenceTests
{
    [Fact]
    public void Core_references_nothing()
    {
        var project = ProjectFile.Load("SMTx.Core");

        Assert.Empty(project.Projects);
        Assert.Empty(project.Packages);
    }
}
