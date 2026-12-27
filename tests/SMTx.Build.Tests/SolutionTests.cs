using System.Text.Json;
using System.Xml.Linq;
using SMTx.Tests.Shared;

namespace SMTx.Build.Tests;

public sealed class SolutionTests
{
    /// <summary>Check runs the tests of the filter, so a test project that is missing there would never run.</summary>
    [Fact]
    public void The_filter_holds_everything_but_the_Android_app()
    {
        string root = ProjectFile.FindRoot();
        using var filter = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "SMTx.Desktop.slnf")));
        string[] all = [.. XDocument.Load(Path.Combine(root, "SMTx.slnx")).Descendants("Project").Select(project => (string)project.Attribute("Path")!)];
        Assert.Contains(AndroidPackage.Project, all);
        Assert.Equal(
            all.Where(path => path != AndroidPackage.Project).Order(StringComparer.Ordinal),
            filter.RootElement.GetProperty("solution").GetProperty("projects").EnumerateArray().Select(path => path.GetString()!.Replace('\\', '/')).Order(StringComparer.Ordinal));
    }
}
