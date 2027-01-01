using System.Collections.Immutable;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Core.Sources;
using SMTx.Eve.SignIn;

namespace SMTx.App.Characters;

/// <param name="Text">The implant's slot and name.</param>
/// <param name="Slot">Shown in place of the picture. Empty for special implants that have no slot in the game.</param>
/// <param name="Picture">Null until it is available.</param>
public sealed record ImplantItem(string Text, string Slot, byte[]? Picture);

/// <summary>The implants in one clone, by slot.</summary>
public sealed record ImplantSet(ImmutableArray<ImplantItem> Items)
{
    public bool IsEmpty => Items.IsEmpty;

    /// <summary>One name per line, for reading without a mouse and for copying.</summary>
    public string Names => string.Join('\n', Items.Select(item => item.Text));

    // The compiler-generated version would treat two lists with the same implants as different.
    public bool Equals(ImplantSet? other) => other is not null && Items.SequenceEqual(other.Items);

    public override int GetHashCode() => Names.GetHashCode(StringComparison.Ordinal);
}

/// <summary>A clone or the home station, as shown on the page.</summary>
/// <param name="Title">The player's name for the clone, or otherwise its location.</param>
/// <param name="Place">The clone's location. Null if the title already gives it.</param>
/// <param name="Implants">Null where there is nothing to say about them.</param>
/// <param name="System">Null if it is unknown or not on the map.</param>
public sealed record CloneItem(string Title, string? Place, ImplantSet? Implants, SystemId? System);

// The character's home station, and the implants in each clone.
public sealed partial class CharacterItem
{
    private ImmutableArray<CloneItem> _jumpClones = [];
    private ImplantSet? _implantsNow;

    /// <summary>Whether EVE has reported the character's clones.</summary>
    public bool HasClones => Clones is not null;

    /// <summary>Why no clones are shown. Null if they are.</summary>
    public string? ClonesMissing => HasClones ? null
        : !IsSignedIn ? Strings.PermissionsNone
        : IsLost ? Strings.SignInAgain
        : NeedsClonePermission ? Strings.ClonesNeedSignIn
        : signIn.CloneStatusOf(_now.Id!.Value).State == SourceState.Unavailable ? Strings.SignInNoAnswer : Strings.ClonesWaiting;

    /// <summary>The character is signed in, but has not granted this permission.</summary>
    public bool NeedsClonePermission => !HasClones && _now.Id is { } id && signIn.PermissionsOf(id) is { } allowed && !Scopes.Clones.All(allowed.Contains);

    /// <summary>Where the character wakes up after losing their pod.</summary>
    public CloneItem? Home => Clones?.Home is { } home ? new(NameOf(home), null, null, SystemOf(home)) : null;

    /// <summary>The same object as before if nothing in it has changed.</summary>
    public ImplantSet? ImplantsNow
    {
        get
        {
            var now = Clones is { } clones ? Show(clones.Implants) : null;
            return _implantsNow = now == _implantsNow ? _implantsNow : now;
        }
    }

    /// <summary>The same list as before if nothing in it has changed.</summary>
    public ImmutableArray<CloneItem> JumpClones => _jumpClones = Keep(_jumpClones, FindJumpClones());

    public string JumpClonesText => $"{Strings.JumpClones} ({JumpClones.Length})";

    public bool HasNoJumpClones => HasClones && JumpClones.IsEmpty;

    public string? LastCloneJump => Clones?.LastJump is { } jump
        ? $"{Strings.LastCloneJump}: {Strings.Format(Strings.TimeAgo, WorldText.Length(live.Now > jump ? live.Now - jump : TimeSpan.Zero))}" : null;

    private CloneState? Clones => _now.Id is { } id ? signIn.ClonesOf(id) : null;

    [RelayCommand]
    private void ShowSystem(SystemId? system)
    {
        if (system is { } known)
        {
            navigation.ShowSystem(known);
        }
    }

    private ImmutableArray<CloneItem> FindJumpClones() => Clones is not { } clones ? [] :
    [
        .. clones.Jumps.Select(clone => clone.Name is { } name
            ? new CloneItem(name, NameOf(clone.Place), Show(clone.Implants), SystemOf(clone.Place))
            : new CloneItem(NameOf(clone.Place), null, Show(clone.Implants), SystemOf(clone.Place)))
            .OrderBy(clone => clone.Title, StringComparer.CurrentCultureIgnoreCase),
    ];

    private string NameOf(ClonePlace place) => maps.NameOf(place, world);

    private SystemId? SystemOf(ClonePlace place) => maps.SystemOf(place);

    private ImplantSet Show(ImmutableArray<ImplantId> implants) => new(
    [
        .. implants.Select(id => (Id: id, Implant: world.Implants.Find(id))).OrderBy(found => found.Implant?.Slot ?? int.MaxValue).Select(found => found.Implant switch
        {
            // An implant that is newer than the app.
            null => new ImplantItem(world.NameOf(found.Id.Value) ?? Strings.UnknownName, "", world.IconOf(found.Id)),
            { Slot: >= 1 and <= ImplantData.Slots } known => new(Strings.Format(Strings.ImplantSlot, known.Slot, known.Name.In(maps.Language)), $"{known.Slot}", world.IconOf(found.Id)),
            var special => new(special.Name.In(maps.Language), "", world.IconOf(found.Id)),
        }),
    ]);
}
