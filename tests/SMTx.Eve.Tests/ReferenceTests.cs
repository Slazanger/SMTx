using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests;

public sealed class ReferenceTests
{
    [Fact]
    public void Eve_references_only_Core_and_no_UI()
    {
        var project = ProjectFile.Load("SMTx.Eve");

        Assert.Equal(["SMTx.Core"], project.Projects);
        Assert.DoesNotContain(project.Packages, package => package.StartsWith("Avalonia", StringComparison.Ordinal));
        Assert.DoesNotContain("SkiaSharp", project.Packages);
    }
}
