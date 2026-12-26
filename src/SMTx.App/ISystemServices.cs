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

    /// <summary>Shows a folder in the file manager. False if that did not work.</summary>
    Task<bool> OpenFolderAsync(string folder);

    /// <summary>Lets the player choose a folder. Null if they did not.</summary>
    Task<string?> PickFolderAsync(string title, string? start);

    /// <summary>Lets the player choose a file, and reads it. Null if they did not.</summary>
    /// <exception cref="IOException">It cannot be read, or has more than this many bytes.</exception>
    Task<string?> OpenFileAsync(string title, int most);

    /// <summary>Lets the player choose where to put a text. False if they did not.</summary>
    /// <param name="name">What the file is called, unless the player wants something else.</param>
    /// <exception cref="IOException">It cannot be written.</exception>
    Task<bool> SaveFileAsync(string title, string name, string text);
}
