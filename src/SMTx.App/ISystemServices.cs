namespace SMTx.App;

/// <summary>What the app asks of the operating system.</summary>
public interface ISystemServices
{
    /// <summary>Puts a text on the clipboard. False if that did not work, such as when another program is using it.</summary>
    Task<bool> CopyAsync(string text);

    /// <summary>Opens a page in the player's browser. False if that did not work.</summary>
    Task<bool> OpenAsync(Uri page);
}
