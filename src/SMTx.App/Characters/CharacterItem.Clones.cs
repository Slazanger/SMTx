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

/// <summary>A clone, or the home station, as the page shows it.</summary>
/// <param name="Title">What the player called the clone, or else where it is.</param>
/// <param name="Place">Where it is. Null if the title says so.</param>
/// <param name="Implants">One on each line. Null where there is nothing to say about them.</param>
/// <param name="System">Null if it is not known, or not on the map.</param>
public sealed record CloneItem(string Title, string? Place, string? Implants, SystemId? System);

// Where a character wakes up, and which implants wait in which clone.
public sealed partial class CharacterItem
{
    private ImmutableArray<CloneItem> _jumpClones = [];

    /// <summary>EVE told about the clones.</summary>
    public bool HasClones => Clones is not null;

    /// <summary>Why there is nothing to see. Null if there is.</summary>
    public string? ClonesMissing => HasClones ? null
        : !IsSignedIn ? Strings.PermissionsNone
        : IsLost ? Strings.SignInAgain
        : NeedsClonePermission ? Strings.ClonesNeedSignIn
        : signIn.CloneStatusOf(_now.Id!.Value).State == SourceState.Unavailable ? Strings.SignInNoAnswer : Strings.ClonesWaiting;

    /// <summary>They are signed in, but did not allow this.</summary>
    public bool NeedsClonePermission => !HasClones && _now.Id is { } id && signIn.PermissionsOf(id) is { } allowed && !Scopes.Clones.All(allowed.Contains);

    /// <summary>Where they wake up after losing the pod.</summary>
    public CloneItem? Home => Clones?.Home is { } home ? new(NameOf(home), null, null, SystemOf(home)) : null;

    public string? ImplantsNow => Clones is { } clones ? NameAll(clones.Implants) : null;

    /// <summary>The same list as before while nothing in it changed.</summary>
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
            ? new CloneItem(name, NameOf(clone.Place), NameAll(clone.Implants), SystemOf(clone.Place))
            : new CloneItem(NameOf(clone.Place), null, NameAll(clone.Implants), SystemOf(clone.Place)))
            .OrderBy(clone => clone.Title, StringComparer.CurrentCultureIgnoreCase),
    ];

    private string NameOf(ClonePlace place) => maps.Data.FindStation(place.Id) is { } station ? station.NameIn(maps.Language, maps.Data[station.System].Name)
        : place.IsStructure ? place.Name ?? Strings.StructureUnnamed
        : world.NameOf(place.Id) ?? Strings.UnknownName;

    private SystemId? SystemOf(ClonePlace place) => (maps.Data.FindStation(place.Id)?.System ?? place.System) is { } system && maps.Data.Find(system) is not null ? system : null;

    private string NameAll(ImmutableArray<ImplantId> implants)
    {
        if (implants.IsEmpty)
        {
            return Strings.ImplantsNone;
        }

        var lines = implants.Select(id => (Id: id, Implant: world.Implants.Find(id))).OrderBy(found => found.Implant?.Slot ?? int.MaxValue).Select(found => found.Implant switch
        {
            // Newer than the app.
            null => world.NameOf(found.Id.Value) ?? Strings.UnknownName,
            { Slot: >= 1 and <= ImplantData.Slots } known => Strings.Format(Strings.ImplantSlot, known.Slot, known.Name.In(maps.Language)),
            var special => special.Name.In(maps.Language),
        });
        return string.Join('\n', lines);
    }
}
