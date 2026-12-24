namespace SMTx.App;

/// <summary>What the app asks of the operating system.</summary>
public interface ISystemServices
{
    /// <summary>Puts a text on the clipboard. False if that did not work, such as when another program is using it.</summary>
    Task<bool> CopyAsync(string text);

    /// <summary>The text on the clipboard. Null if there is none, or if it cannot be read. Only ask when the player wants it.</summary>
    Task<string?> ReadClipboardAsync();

    /// <summary>Opens a page in the player's browser. False if that did not work.</summary>
    Task<bool> OpenAsync(Uri page);

    /// <summary>Lets the player choose a folder. Null if they did not.</summary>
    Task<string?> PickFolderAsync(string title, string? start);
}
