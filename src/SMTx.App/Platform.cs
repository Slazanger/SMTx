using System.Globalization;
using SMTx.App.Diagnostics;
using SMTx.App.Panels;
using SMTx.App.Updates;
using SMTx.Core.Characters;
using SMTx.Eve.SignIn;
using SMTx.Map;

namespace SMTx.App;

/// <summary>What the device can do for the app, given by the entry-point project. Everything that is null does not exist there.</summary>
/// <param name="FindLogFolders">Looks for EVE's "logs" folder. Can take a moment, so call it off the UI thread.</param>
/// <param name="EveClientId">The client ID of the application at EVE that this build came with. Null if the player has to enter their own.</param>
/// <param name="Updater">Null if this copy cannot update itself, such as one that a developer just built.</param>
/// <param name="Log">What the app writes down about itself. Null if nobody keeps it.</param>
/// <param name="IsCompanion">A phone, a tablet or a browser: one window, and fixed layouts instead of docking (decision 0003).</param>
/// <param name="SignInCallback">How the browser brings the player back after signing in. Null for a port on this computer.</param>
/// <param name="MapFonts">Null if the system has fonts to give.</param>
/// <param name="Http">Makes the way to the internet. Null for the usual one, with connections of our own.</param>
/// <param name="KeepFiles">Called when the files in the settings folder have to last from now on. Null where files always do.</param>
/// <param name="Restart">Starts the app again with the saved settings, after the player chose another language. Null where that is not needed.</param>
/// <param name="IsWebPage">The app runs in a browser, which does not let it ask every source.</param>
/// <param name="FindSmt">The folder where SMT keeps its settings. Null if SMT was never used here. It is not read before the player asks for it.</param>
public sealed record Platform(
    Capabilities Device = Capabilities.None,
    Func<IReadOnlyList<string>>? FindLogFolders = null,
    IEveWindows? EveWindows = null,
    ISoundPlayer? Sounds = null,
    ISpeaker? Speaker = null,
    IWindowFlasher? Flasher = null,
    ITokenStore? Tokens = null,
    IOverlayPlatform? Overlays = null,
    ITray? Tray = null,
    string? EveClientId = null,
    Func<string?>? FindSmt = null,
    IOnlyCopy? OnlyCopy = null,
    IUpdater? Updater = null,
    AppLog? Log = null,
    bool IsCompanion = false,
    AppCallback? SignInCallback = null,
    MapFonts? MapFonts = null,
    Func<HttpMessageInvoker>? Http = null,
    Action? KeepFiles = null,
    Action? Restart = null,
    bool IsWebPage = false)
{
    public static Platform Nothing { get; } = new();
}

/// <summary>This copy of the app is the only one that uses its settings.</summary>
public interface IOnlyCopy
{
    /// <summary>The player started the app a second time and wants to see its window. A call from before this is not lost.</summary>
    /// <param name="show">Called on any thread.</param>
    void WhenCalled(Action show);
}

/// <summary>Keeps the refresh token of each signed-in character where the operating system keeps passwords. Safe for several threads.</summary>
public interface ITokenStore
{
    /// <summary>Null if there is none.</summary>
    /// <exception cref="TokenStoreException">The store is locked or broken.</exception>
    Task<string?> LoadAsync(CharacterId character, CancellationToken cancel);

    /// <exception cref="TokenStoreException">The store is locked or broken.</exception>
    Task SaveAsync(CharacterId character, string token, CancellationToken cancel);

    /// <summary>Does nothing if there is none.</summary>
    /// <exception cref="TokenStoreException">The store is locked or broken.</exception>
    Task DeleteAsync(CharacterId character, CancellationToken cancel);
}

/// <summary>The credential store does not work. The message never holds a token.</summary>
public sealed class TokenStoreException(string message) : Exception(message);

/// <summary>The place for small pictures of running programs, beside the clock or in the menu bar.</summary>
public interface ITray
{
    /// <summary>Puts the app's picture there, until the answer is disposed of. Call it on the UI thread.</summary>
    /// <param name="open">A click on the picture, or the first entry of its menu.</param>
    /// <param name="quit">The last entry of its menu.</param>
    /// <returns>Null if there is no such place, also if it went away. The window must stay then, or nothing could bring it back.</returns>
    IDisposable? Show(string openText, string quitText, Action open, Action quit);
}

/// <summary>What the system can do for windows that lie above the game. Avalonia itself makes them see-through and keeps them on top.</summary>
public interface IOverlayPlatform
{
    OverlaySupport Support { get; }

    /// <summary>Sends clicks on a window to whatever is behind it, or takes them again. Also puts the window above the game where that takes more than usual.</summary>
    /// <returns>False if the system did not do it.</returns>
    bool LetClicksThrough(nint window, bool through);

    /// <summary>Asks for Ctrl+Alt+Shift+T, also while another program has the keyboard. Dispose of the answer to let go of it.</summary>
    /// <param name="pressed">Called on any thread.</param>
    /// <returns>Null if another program has these keys.</returns>
    IDisposable? TakeHotkey(Action pressed);
}

/// <param name="ClickThrough">Clicks can go through a window.</param>
/// <param name="Hotkey">Keys can be used while another program has the keyboard.</param>
/// <param name="StaysOnTop">The desktop is known to keep such windows on top. Under Wayland it may do what it likes.</param>
public sealed record OverlaySupport(bool ClickThrough, bool Hotkey, bool StaysOnTop);

public interface ISoundPlayer
{
    /// <summary>Starts to play a WAV file and returns at once. A sound that is still playing stops.</summary>
    void Play(byte[] wav);
}

public interface ISpeaker
{
    /// <summary>Starts to read a text out and returns at once. False if there is no voice for the language.</summary>
    /// <param name="volume">From 0 to 1.</param>
    bool Speak(string text, double volume, CultureInfo language);
}

public interface IWindowFlasher
{
    /// <summary>Makes a window ask for attention a few times, unless the player is using it.</summary>
    void Flash(nint window);
}

/// <summary>Sees the windows of running EVE clients. Their titles say which character is logged in.</summary>
public interface IEveWindows
{
    EveWindows Look();
}

/// <param name="Characters">The characters with an open client.</param>
/// <param name="Focused">The character whose client the player is using right now, or null.</param>
public sealed record EveWindows(IReadOnlySet<string> Characters, string? Focused)
{
    private const string Start = "EVE - ";

    /// <summary>The character in the title of an EVE window, or null for other windows.</summary>
    public static string? CharacterIn(string title) => title.StartsWith(Start, StringComparison.Ordinal) && title.Length > Start.Length ? title[Start.Length..].Trim() : null;
}
