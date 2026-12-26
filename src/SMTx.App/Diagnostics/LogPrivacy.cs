using System.Text.RegularExpressions;

namespace SMTx.App.Diagnostics;

/// <summary>
/// Takes out of the log what is about the player, because reports of problems are public. It is the second line of defence: whoever writes to the log leaves tokens, names and
/// chat out in the first place. Safe for several threads.
/// </summary>
/// <param name="home">The player's own folder. Null if there is none.</param>
/// <param name="private">Words that name the player or the computer when they are a part of a path.</param>
public sealed partial class LogPrivacy(string? home, params IReadOnlyList<string> @private)
{
    private const int ShortestName = 3; // of a character in EVE

    // Written with either kind of slash, and with two where a text is quoted.
    private readonly Regex? _home = string.IsNullOrEmpty(home) || home.Length < 4 ? null
        : new Regex($@"{(home[0] is '/' or '\\' ? @"[\\/]+" : "")}{string.Join(@"[\\/]+", home.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape))}(?![\w.-])", RegexOptions.IgnoreCase);

    private readonly Regex? _private = @private.Where(word => word.Length > 0).Select(Regex.Escape).ToList() is { Count: > 0 } words
        ? new Regex($@"(?<=[\\/])(?:{string.Join('|', words)})(?=[\\/'""]|$)", RegexOptions.IgnoreCase | RegexOptions.Multiline) : null;

    private volatile Regex? _names;

    public static LogPrivacy ForThisComputer() =>
        new(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName, Environment.MachineName);

    /// <summary>The player's characters, in place of those named before.</summary>
    public void Hide(IEnumerable<string> characters)
    {
        // The longest first, because one name can be the start of another.
        var names = characters.Where(name => name.Length >= ShortestName).Distinct().OrderByDescending(name => name.Length).Select(Regex.Escape).ToList();
        _names = names.Count == 0 ? null : new Regex($@"(?<!\w)(?:{string.Join('|', names)})(?!\w)");
    }

    public string Clean(string text)
    {
        text = EveLogs().Replace(text, "{EVE log}.txt"); // first, because such a name can look like a secret
        text = Secrets().Replace(text, "$1{secret}");
        text = Tokens().Replace(text, "{secret}");
        text = Ids().Replace(text, "$1{id}");
        text = _names?.Replace(text, "{character}") ?? text;
        text = _home?.Replace(text, "~") ?? text;
        return _private?.Replace(text, "{private}") ?? text;
    }

    // What follows a word that announces a secret, such as in the address that the browser comes back to.
    [GeneratedRegex(@"(\bBearer\s+|\b(?:access_token|refresh_token|token|code|code_verifier|code_challenge|state|client_id)=)[^\s&""']+", RegexOptions.IgnoreCase)]
    private static partial Regex Secrets();

    // An access token, or anything long that looks as if it were made by chance, such as a client ID.
    [GeneratedRegex(@"\beyJ[\w-]+(?:\.[\w-]+)*|(?<![\w+=-])(?=[A-Za-z_+=-]*\d)[A-Za-z0-9_+=-]{32,}")]
    private static partial Regex Tokens();

    // The name of a chat log holds the channel and the ID of the character.
    [GeneratedRegex(@"[^\\/'""\r\n]*\d{8}_\d{6}(?:_\d+)?\.txt", RegexOptions.IgnoreCase)]
    private static partial Regex EveLogs();

    [GeneratedRegex(@"(\b(?:character|corporation|alliance|fleet)(?:s|_?id)?[\s/:=""]+)\d+", RegexOptions.IgnoreCase)]
    private static partial Regex Ids();
}
