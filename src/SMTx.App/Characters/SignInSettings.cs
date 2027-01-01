namespace SMTx.App.Characters;

/// <summary>A signed-in character. The token is in the operating system's credential store, never here.</summary>
/// <param name="Client">The EVE application that the token belongs to.</param>
public sealed record SavedSignIn(long Id, string Name, string Client);

/// <param name="Client">The client ID of the application that the player registered at EVE. Only used by a build that does not include one.</param>
/// <param name="Contacts">Also request the contact lists, which the map needs for standings.</param>
/// <param name="Waypoints">Request permission to set the route in the game.</param>
/// <param name="Structures">Request the structures that the character can see, to find jump bridges.</param>
/// <param name="Fleet">Request the members of the character's fleet, and their locations.</param>
/// <param name="Clones">Request the character's clones, implants and home station.</param>
public sealed record SignInSettings(string? Client = null, bool Contacts = true, IReadOnlyList<SavedSignIn>? Characters = null, bool Waypoints = false, bool Structures = false, bool Fleet = false,
    bool Clones = false);
