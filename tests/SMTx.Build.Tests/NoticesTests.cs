using System.Text.Json;
using SMTx.App.About;
using SMTx.Tests.Shared;

namespace SMTx.Build.Tests;

/// <summary>Holds the licence notices to what the app is really made of.</summary>
public sealed class NoticesTests
{
    private static readonly string Folder = Path.Combine(ProjectFile.FindRoot(), "licences");
    private readonly Notices _notices = NoticeFiles.Read(ProjectFile.FindRoot());

    [Fact]
    public void Every_package_the_app_can_ship_has_a_notice() => Assert.Empty(_notices.Missing(Locked()));

    [Fact]
    public void A_package_without_a_notice_is_found() => Assert.Equal(["Avaloniax", "New.Library"], _notices.Missing(["New.Library", "Avalonia.Skia", "Avaloniax"]));

    [Fact]
    public void No_notice_is_left_over()
    {
        string[] shipped = [.. Locked(), "runtimepack.Microsoft.NETCore.App.Runtime.win-x64"];
        Assert.All(_notices.Components.SelectMany(component => component.Packages.Select(pattern => component with { Packages = [pattern] })), component =>
            Assert.True(shipped.Any(component.Covers), $"Nothing is called {component.Packages[0]} any more."));
        Assert.Equal(
            Directory.EnumerateFiles(Path.Combine(Folder, "texts")).Select(Path.GetFileName).Order(StringComparer.Ordinal),
            _notices.Components.SelectMany(component => component.Texts).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Each_one_says_whose_it_is_and_has_a_text()
    {
        Assert.All(_notices.Components, component =>
        {
            Assert.True(component.Notice is not null || component.Texts.Count > 0, component.Name);
            Assert.True(component.Packages.Count == 0 || component.Texts.Count > 0, component.Name);
            Assert.False(component.Texts.Contains("MIT.txt") && component.Notice is null, $"{component.Name}: the general text of the MIT licence names nobody.");
            Assert.Contains(component.Name, _notices.All(), StringComparison.Ordinal);
        });
    }

    [Fact]
    public void What_a_published_app_holds_is_read_from_its_own_list()
    {
        string folder = Directory.CreateTempSubdirectory("smtx-notices-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "SMTx.Desktop.deps.json"), """
                {"libraries":{"SMTx.App/1.0.0":{"type":"project"},"Avalonia/12.2.2":{"type":"package"},"New.Library/1.0.0":{"type":"package"},
                "runtimepack.Microsoft.NETCore.App.Runtime.linux-x64/10.0.16":{"type":"runtimepack"}}}
                """);

            var error = Assert.Throws<BuildException>(() => NoticeFiles.Add(ProjectFile.FindRoot(), folder));
            Assert.Contains("New.Library", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("Avalonia", error.Message, StringComparison.Ordinal);

            File.WriteAllText(Path.Combine(folder, "SMTx.Desktop.deps.json"), """{"libraries":{"Avalonia/12.2.2":{"type":"package"}}}""");
            NoticeFiles.Add(ProjectFile.FindRoot(), folder);
            Assert.Contains("AvaloniaUI", File.ReadAllText(Path.Combine(folder, "THIRD-PARTY-NOTICES.txt")), StringComparison.Ordinal);
            Assert.StartsWith("MIT License", File.ReadAllText(Path.Combine(folder, "LICENSE.txt")), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Everything in the lock file of the app, for every system.</summary>
    private static string[] Locked()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(ProjectFile.FindRoot(), "src", "SMTx.Desktop", "packages.lock.json")));
        return [.. file.RootElement.GetProperty("dependencies").EnumerateObject()
            .SelectMany(system => system.Value.EnumerateObject())
            .Where(package => package.Value.GetProperty("type").GetString() != "Project")
            .Select(package => package.Name)
            .Distinct()];
    }
}
