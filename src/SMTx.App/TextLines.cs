namespace SMTx.App;

/// <summary>Lists that the player edits as text, with one entry per line.</summary>
internal static class TextLines
{
    public static string Join(IEnumerable<string>? entries) => string.Join('\n', entries ?? []);

    public static IReadOnlyList<string> Split(string? text) => [.. (text ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];
}
