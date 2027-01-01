namespace SMTx.App;

/// <summary>Operating system services that the app uses.</summary>
public interface ISystemServices
{
    /// <summary>Copies text to the clipboard. False if that failed, for example because another program is using the clipboard.</summary>
    Task<bool> CopyAsync(string text);

    /// <summary>The text on the clipboard. Null if there is none or it cannot be read. Only call this when the player asks for it.</summary>
    Task<string?> ReadClipboardAsync();

    /// <summary>Opens a page in the player's browser. False if that failed.</summary>
    Task<bool> OpenAsync(Uri page);

    /// <summary>Shows a folder in the file manager. False if that failed.</summary>
    Task<bool> OpenFolderAsync(string folder);

    /// <summary>Lets the player choose a folder. Null if they did not choose one.</summary>
    Task<string?> PickFolderAsync(string title, string? start);

    /// <summary>Lets the player choose a file, and reads it. Null if they did not choose one.</summary>
    /// <exception cref="IOException">The file cannot be read, or is larger than this many bytes.</exception>
    Task<string?> OpenFileAsync(string title, int most);

    /// <summary>Lets the player choose where to save a text. False if they did not choose a place.</summary>
    /// <param name="name">The suggested file name.</param>
    /// <exception cref="IOException">The file cannot be written.</exception>
    Task<bool> SaveFileAsync(string title, string name, string text);
}
