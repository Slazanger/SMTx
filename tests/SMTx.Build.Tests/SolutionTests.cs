using System.Text.Json;
using System.Xml.Linq;
using SMTx.Tests.Shared;

namespace SMTx.Build.Tests;

public sealed class SolutionTests
{
    /// <summary>The Check workflow runs the tests in the filter, so a test project missing from it would never run.</summary>
    [Fact]
    public void The_filter_holds_everything_but_the_apps_for_Android_and_browsers()
    {
        string root = ProjectFile.FindRoot();
        using var filter = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "SMTx.Desktop.slnf")));
        string[] all = [.. XDocument.Load(Path.Combine(root, "SMTx.slnx")).Descendants("Project").Select(project => (string)project.Attribute("Path")!)];
        string[] left = [AndroidPackage.Project, BrowserPackage.Project];
        Assert.All(left, project => Assert.Contains(project, all));
        Assert.Equal(
            all.Except(left).Order(StringComparer.Ordinal),
            filter.RootElement.GetProperty("solution").GetProperty("projects").EnumerateArray().Select(path => path.GetString()!.Replace('\\', '/')).Order(StringComparer.Ordinal));
    }
}
