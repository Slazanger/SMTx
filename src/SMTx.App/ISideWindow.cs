namespace SMTx.App;

/// <summary>Something with a window of its own beside the main one, which stays open with it.</summary>
public interface ISideWindow
{
    /// <summary>The window should come into view, also if it already is somewhere.</summary>
    event Action? Requested;

    /// <summary>The player has it open.</summary>
    bool IsOpen { get; }

    /// <summary>The player closed it.</summary>
    void Close();
}
