namespace SMTx.Core.Intel;

/// <summary>The player's choices for intel channels.</summary>
/// <param name="Channels">Read channels whose name contains one of these.</param>
/// <param name="ClearWords">Whole words or phrases that mean a system is clear.</param>
/// <param name="Ignored">Ignore messages that contain one of these texts, or whose sender's name does.</param>
public sealed record IntelFilters(IReadOnlyList<string> Channels, IReadOnlyList<string> ClearWords, IReadOnlyList<string> Ignored)
{
    /// <summary>SMT also ignored "Status". That is a question, which SMTx recognises.</summary>
    public static IntelFilters Default { get; } = new(["Int"], ["Clr", "Clear"], []);

    // The names of log files, which players also see, have "_" in place of characters that are not allowed in file names.
    private const string NotInFileNames = "\\/:*?\"<>|";

    public bool WantsChannel(string channel) => Matches([.. Channels.Select(AsInFileName)], AsInFileName(channel));

    /// <summary>A filter can also match the name of the sender.</summary>
    public bool Ignores(string sender, string text) => Matches(Ignored, text) || Matches(Ignored, sender);

    /// <summary>True if the text contains any of the filters. An empty filter would match everything, so it is ignored.</summary>
    public static bool Matches(IReadOnlyList<string> filters, string text) =>
        filters.Any(filter => !string.IsNullOrWhiteSpace(filter) && text.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string AsInFileName(string name) => string.Concat(name.Select(c => NotInFileNames.Contains(c) ? '_' : c));
}
