using System.Text.Json;
using SMTx.App.About;

namespace SMTx.Build;

/// <summary>Puts the licences into a published app, and refuses an app that contains a library without a notice.</summary>
internal static class NoticeFiles
{
    public static Notices Read(string root) =>
        new(name => File.ReadAllText(name == "components.json" ? Path.Combine(root, "licences", name) : Path.Combine(root, "licences", "texts", name)));

    /// <param name="app">The folder with the published app.</param>
    public static void Add(string root, string app)
    {
        // .NET itself loads libraries from this list, so nothing can be in the app without being listed here.
        using var list = JsonDocument.Parse(File.ReadAllText(Path.Combine(app, "SMTx.Desktop.deps.json")));
        var shipped = list.RootElement.GetProperty("libraries").EnumerateObject()
            .Where(library => library.Value.GetProperty("type").GetString() != "project")
            .Select(library => library.Name.Split('/')[0]);

        var notices = Read(root);
        Check(notices, shipped);
        File.WriteAllText(Path.Combine(app, "THIRD-PARTY-NOTICES.txt"), notices.All());
        File.Copy(Path.Combine(root, "LICENSE"), Path.Combine(app, "LICENSE.txt"), overwrite: true);
    }

    /// <summary>The same for Android and the browser, where everything is packed together. Players read the notices in the app.</summary>
    /// <param name="project">The name of the project.</param>
    public static void CheckLocked(string root, string project) => Check(Read(root), PackagesIn(Path.Combine(root, "src", project, "packages.lock.json")));

    /// <summary>Every package in a lock file that could be in the app.</summary>
    internal static IEnumerable<string> PackagesIn(string lockFile)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(lockFile));
        return [.. file.RootElement.GetProperty("dependencies").EnumerateObject()
            .SelectMany(system => system.Value.EnumerateObject())
            .Where(package => package.Value.GetProperty("type").GetString() != "Project")
            .Select(package => package.Name)
            .Where(name => name is not ("Microsoft.NET.ILLink.Tasks" or "Microsoft.NET.Sdk.WebAssembly.Pack")) // parts of the build, not of the app
            .Distinct()];
    }

    private static void Check(Notices notices, IEnumerable<string> shipped)
    {
        if (notices.Missing(shipped) is { Count: > 0 } missing)
        {
            throw new BuildException($"No licence notice for {string.Join(", ", missing)}. Add it to licences/components.json.");
        }
    }
}
