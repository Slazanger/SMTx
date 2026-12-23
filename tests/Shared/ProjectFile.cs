using System.Xml.Linq;

namespace SMTx.Tests.Shared;

/// <summary>
/// Reads what a project declares, so that tests can hold it to the layout table in CLAUDE.md. A compiled assembly
/// cannot show this: the compiler leaves out references that no code uses yet.
/// </summary>
internal sealed record ProjectFile(IReadOnlyList<string> Projects, IReadOnlyList<string> Packages)
{
    public static ProjectFile Load(string name)
    {
        var document = XDocument.Load(Path.Combine(FindRoot(), "src", name, name + ".csproj"));
        return new ProjectFile(
            [.. Includes(document, "ProjectReference").Select(path => Path.GetFileNameWithoutExtension(path)).Order(StringComparer.Ordinal)],
            [.. Includes(document, "PackageReference").Order(StringComparer.Ordinal)]);
    }

    private static IEnumerable<string> Includes(XDocument document, string element) =>
        document.Descendants(element).Select(reference => (string?)reference.Attribute("Include") ?? "");

    private static string FindRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "SMTx.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException($"SMTx.slnx was not found above {AppContext.BaseDirectory}");
    }
}
