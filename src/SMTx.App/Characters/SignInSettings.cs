namespace SMTx.App.Characters;

/// <summary>A character that is signed in. The token is in the operating system's credential store, never here.</summary>
/// <param name="Client">The application at EVE that the token belongs to.</param>
public sealed record SavedSignIn(long Id, string Name, string Client);

/// <param name="Client">The client ID of the application that the player registered at EVE. Used only by a build that came without one.</param>
/// <param name="Contacts">Ask EVE for the contact lists too, which the map needs for standings.</param>
/// <param name="Waypoints">Ask to set the route in the game.</param>
/// <param name="Structures">Ask which structures the character may see, to find jump bridges.</param>
/// <param name="Fleet">Ask who is in the character's fleet, and where.</param>
/// <param name="Clones">Ask for the character's clones, implants and home station.</param>
public sealed record SignInSettings(string? Client = null, bool Contacts = true, IReadOnlyList<SavedSignIn>? Characters = null, bool Waypoints = false, bool Structures = false, bool Fleet = false,
    bool Clones = false);
