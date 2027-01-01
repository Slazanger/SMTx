namespace SMTx.App;

/// <summary>A view with its own window beside the main one, which stays open alongside it.</summary>
public interface ISideWindow
{
    /// <summary>Raised when the window should come into view, even if it is already open.</summary>
    event Action? Requested;

    /// <summary>Whether the player has the window open.</summary>
    bool IsOpen { get; }

    /// <summary>Called when the player has closed the window.</summary>
    void Close();
}
