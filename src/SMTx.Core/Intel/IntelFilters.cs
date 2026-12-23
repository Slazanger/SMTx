namespace SMTx.Core.Intel;

/// <summary>What the player decides about intel channels.</summary>
/// <param name="Channels">Read channels with one of these in their name.</param>
/// <param name="ClearWords">Whole words or phrases that say a system is clear.</param>
/// <param name="Ignored">Leave out messages with one of these texts in them or in the name of the sender.</param>
public sealed record IntelFilters(IReadOnlyList<string> Channels, IReadOnlyList<string> ClearWords, IReadOnlyList<string> Ignored)
{
    /// <summary>SMT also ignored "Status". That is a question, which SMTx recognises.</summary>
    public static IntelFilters Default { get; } = new(["Int"], ["Clr", "Clear"], []);

    // The names of log files, which players see too, have "_" for characters that files cannot have.
    private const string NotInFileNames = "\\/:*?\"<>|";

    public bool WantsChannel(string channel) => Matches([.. Channels.Select(AsInFileName)], AsInFileName(channel));

    /// <summary>A filter can also be the name of a player.</summary>
    public bool Ignores(string sender, string text) => Matches(Ignored, text) || Matches(Ignored, sender);

    /// <summary>True if one of the filters is somewhere in the text. An empty filter would match everything, so it never counts.</summary>
    public static bool Matches(IReadOnlyList<string> filters, string text) =>
        filters.Any(filter => !string.IsNullOrWhiteSpace(filter) && text.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string AsInFileName(string name) => string.Concat(name.Select(c => NotInFileNames.Contains(c) ? '_' : c));
}
