using System.Globalization;
using SMTx.App.Diagnostics;
using SMTx.App.Panels;
using SMTx.App.Updates;
using SMTx.Core.Characters;
using SMTx.Eve.SignIn;
using SMTx.Map;

namespace SMTx.App;

/// <summary>What the device can do for the app, as provided by the entry-point project. Anything that is null is not available there.</summary>
/// <param name="FindLogFolders">Looks for EVE's "logs" folder. This can take a moment, so call it off the UI thread.</param>
/// <param name="EveClientId">The client ID of the EVE application that this build came with. Null if the player has to enter their own.</param>
/// <param name="Updater">Null if this copy cannot update itself, such as one that a developer just built.</param>
/// <param name="Log">The app's own log. Null if none is kept.</param>
/// <param name="IsCompanion">Whether this is a phone, a tablet or a browser: one window, and fixed layouts instead of docking (decision 0003).</param>
/// <param name="SignInCallback">How the browser brings the player back after signing in. Null to use a port on this computer.</param>
/// <param name="MapFonts">Null if the system provides fonts.</param>
/// <param name="Http">Creates the handler for internet access. Null for the usual one, with our own connections.</param>
/// <param name="KeepFiles">Called when the files in the settings folder have to be permanent from now on. Null where files always are.</param>
/// <param name="Restart">Restarts the app with the saved settings after the player has chosen another language. Null where that is not needed.</param>
/// <param name="IsWebPage">Whether the app runs in a browser, which does not let it contact every source.</param>
/// <param name="FindSmt">Finds the folder where SMT keeps its settings. Null if SMT was never used here. The folder is not read until the player asks for it.</param>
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
    ISingleInstance? SingleInstance = null,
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

/// <summary>Ensures that only one copy of the app uses its settings.</summary>
public interface ISingleInstance
{
    /// <summary>Registers a handler for when the player starts the app a second time and wants to see its window. Calls from before this are not lost.</summary>
    /// <param name="show">Called on any thread.</param>
    void WhenCalled(Action show);
}

/// <summary>Keeps each signed-in character's refresh token in the operating system's credential store. Thread-safe.</summary>
public interface ITokenStore
{
    /// <summary>Null if there is no token.</summary>
    /// <exception cref="TokenStoreException">The store is locked or broken.</exception>
    Task<string?> LoadAsync(CharacterId character, CancellationToken cancel);

    /// <exception cref="TokenStoreException">The store is locked or broken.</exception>
    Task SaveAsync(CharacterId character, string token, CancellationToken cancel);

    /// <summary>Does nothing if there is no token.</summary>
    /// <exception cref="TokenStoreException">The store is locked or broken.</exception>
    Task DeleteAsync(CharacterId character, CancellationToken cancel);
}

/// <summary>The credential store does not work. The message never contains a token.</summary>
public sealed class TokenStoreException(string message) : Exception(message);

/// <summary>The area for icons of running programs, beside the clock or in the menu bar.</summary>
public interface ITray
{
    /// <summary>Shows the app's icon in the tray until the returned object is disposed. Call it on the UI thread.</summary>
    /// <param name="open">Called for a click on the icon, or the first entry in its menu.</param>
    /// <param name="quit">Called for the last entry in its menu.</param>
    /// <returns>Null if there is no tray, or no longer one. The window must then stay open, because nothing could bring it back.</returns>
    IDisposable? Show(string openText, string quitText, Action open, Action quit);
}

/// <summary>System features for windows above the game. Avalonia itself makes them transparent and keeps them on top.</summary>
public interface IOverlayPlatform
{
    OverlaySupport Support { get; }

    /// <summary>
    /// Lets clicks on a window through to whatever is behind it, or makes the window take them again. Also places the window above the game where that needs extra
    /// work.
    /// </summary>
    /// <returns>False if the system did not do it.</returns>
    bool LetClicksThrough(nint window, bool through);

    /// <summary>
    /// Registers Ctrl+Alt+Shift+T as a hotkey that works even while another program has the keyboard focus. Dispose of the returned object to release it.
    /// </summary>
    /// <param name="pressed">Called on any thread.</param>
    /// <returns>Null if another program uses this hotkey.</returns>
    IDisposable? TakeHotkey(Action pressed);
}

/// <param name="ClickThrough">Whether clicks can go through a window.</param>
/// <param name="Hotkey">Whether a hotkey works while another program has the keyboard focus.</param>
/// <param name="StaysOnTop">Whether the desktop is known to keep such windows on top. Under Wayland it may do as it likes.</param>
public sealed record OverlaySupport(bool ClickThrough, bool Hotkey, bool StaysOnTop);

public interface ISoundPlayer
{
    /// <summary>Starts playing a WAV file and returns immediately. Any sound that is still playing stops.</summary>
    void Play(byte[] wav);
}

public interface ISpeaker
{
    /// <summary>Starts reading a text aloud and returns immediately. False if there is no voice for the language.</summary>
    /// <param name="volume">From 0 to 1.</param>
    bool Speak(string text, double volume, CultureInfo language);
}

public interface IWindowFlasher
{
    /// <summary>Flashes a window a few times to get the player's attention, unless they are already using it.</summary>
    void Flash(nint window);
}

/// <summary>Finds the windows of running EVE clients. Their titles show which character is logged in.</summary>
public interface IEveWindows
{
    EveWindows Look();
}

/// <param name="Characters">The characters with an open client.</param>
/// <param name="Focused">The character whose client the player is currently using. Null if there is none.</param>
public sealed record EveWindows(IReadOnlySet<string> Characters, string? Focused)
{
    private const string Start = "EVE - ";

    /// <summary>The character named in the title of an EVE window. Null for other windows.</summary>
    public static string? CharacterIn(string title) => title.StartsWith(Start, StringComparison.Ordinal) && title.Length > Start.Length ? title[Start.Length..].Trim() : null;
}
