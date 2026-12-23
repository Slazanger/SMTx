using SMTx.Tests.Shared;

namespace SMTx.App.Tests;

public sealed class ReferenceTests
{
    [Fact]
    public void App_references_the_libraries_and_no_desktop_package()
    {
        var project = ProjectFile.Load("SMTx.App");

        Assert.Equal(["SMTx.Core", "SMTx.Eve", "SMTx.Map"], project.Projects);
        Assert.DoesNotContain("Avalonia.Desktop", project.Packages);
    }
}
