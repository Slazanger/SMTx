using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SMTx.App.About;

/// <summary>A third-party part of the app, with the notices that its licence requires us to show. Kept in <c>licences/components.json</c>.</summary>
/// <param name="Notice">The copyright holder, unless the texts already name them.</param>
/// <param name="Packages">The packages it comes in. A "*" at the end matches anything. Empty for data.</param>
/// <param name="Texts">Files in <c>licences/texts</c>.</param>
internal sealed record Component(string Name, string Licence, string Url, string? Notice, IReadOnlyList<string> Packages, IReadOnlyList<string> Texts)
{
    public bool Covers(string package) => Packages.Any(pattern => pattern.EndsWith('*')
        ? package.StartsWith(pattern[..^1], StringComparison.OrdinalIgnoreCase)
        : package.Equals(pattern, StringComparison.OrdinalIgnoreCase));
}

/// <summary>The licence notices. The app shows them, and the build tool, which also compiles this file, includes them in every package.</summary>
/// <param name="read">Reads "components.json" or one of the texts.</param>
internal sealed class Notices(Func<string, string> read)
{
    public IReadOnlyList<Component> Components { get; } =
        JsonSerializer.Deserialize(read("components.json"), NoticesJson.Default.IReadOnlyListComponent) ?? [];

    /// <summary>Everything that must be shown for one component.</summary>
    public string TextOf(Component component) =>
        string.Join("\n\n", new[] { component.Url, component.Notice }.OfType<string>().Concat(component.Texts.Select(text => read(text).ReplaceLineEndings("\n").Trim())));

    /// <summary>Packages not covered by any component. They must not be shipped.</summary>
    public IReadOnlyList<string> Missing(IEnumerable<string> packages) =>
        [.. packages.Where(package => !Components.Any(component => component.Covers(package))).Order(StringComparer.Ordinal)];

    /// <summary>All notices as one file.</summary>
    public string All()
    {
        const string Line = "================================================================================";
        var all = new StringBuilder("SMTx contains the work of others. These are their notices and licences.\n");
        foreach (var component in Components)
        {
            all.Append(CultureInfo.InvariantCulture, $"\n{Line}\n{component.Name}\n{component.Licence}\n{Line}\n\n{TextOf(component)}\n");
        }

        return all.ToString();
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(IReadOnlyList<Component>))]
internal sealed partial class NoticesJson : JsonSerializerContext;
