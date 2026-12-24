using System.Text.Json;
using SMTx.App.About;

namespace SMTx.Build;

/// <summary>Puts the licences into a published app, and refuses one that holds a library without a notice.</summary>
internal static class NoticeFiles
{
    public static Notices Read(string root) =>
        new(name => File.ReadAllText(name == "components.json" ? Path.Combine(root, "licences", name) : Path.Combine(root, "licences", "texts", name)));

    /// <param name="app">The folder with the published app.</param>
    public static void Add(string root, string app)
    {
        // What .NET itself loads from, so nothing can be in the app without being in here.
        using var list = JsonDocument.Parse(File.ReadAllText(Path.Combine(app, "SMTx.Desktop.deps.json")));
        var shipped = list.RootElement.GetProperty("libraries").EnumerateObject()
            .Where(library => library.Value.GetProperty("type").GetString() != "project")
            .Select(library => library.Name.Split('/')[0]);

        var notices = Read(root);
        if (notices.Missing(shipped) is { Count: > 0 } missing)
        {
            throw new BuildException($"No licence notice for {string.Join(", ", missing)}. Add it to licences/components.json.");
        }

        File.WriteAllText(Path.Combine(app, "THIRD-PARTY-NOTICES.txt"), notices.All());
        File.Copy(Path.Combine(root, "LICENSE"), Path.Combine(app, "LICENSE.txt"), overwrite: true);
    }
}
