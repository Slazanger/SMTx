using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Details;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Overlay;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Core.Routes;
using SMTx.Eve.SignIn;

namespace SMTx.App.Characters;

/// <summary>
/// The choices in the boxes on a character's page. All characters share the same lists: when the page switches to another character, a box with a new list
/// briefly keeps its position in it,
/// and would write that to that character's settings.
/// </summary>
public sealed class CharacterChoices
{
    public IReadOnlyList<Choice<JumpClass>> Ships { get; } = TravelText.Ships;

    public IReadOnlyList<Choice<RouteMode>> Modes { get; } = TravelText.Modes;

    public IReadOnlyList<Choice<HoleSize>> Sizes { get; } = TravelText.Sizes;
}

/// <summary>One of the player's characters: what is known about them, and the player's settings for them.</summary>
public sealed partial class CharacterItem(
    Character character, LiveData live, WorldData world, LiveSituation situation, SignInService signIn, TravelService travel, OverlayService? overlays, MapWorkspace maps, Navigation navigation, SettingsService settings, SystemActions actions,
    CharacterChoices choices) : ObservableObject
{
    private Character _now = character;
    private ImmutableArray<Fact> _facts = [];
    private ImmutableArray<CharacterPermission> _permissions = [];

    public string Name => _now.Name;

    /// <summary>The character's location, and whether their client is running.</summary>
    public string Place => _now.PlaceIn(maps);

    /// <summary>Null while there is none, or if the character's ID is unknown.</summary>
    public byte[]? Portrait => _now.Id is { } id ? world.PortraitOf(id) : null;

    public bool IsSignedIn => signIn.IsSignedIn(_now.Id);

    /// <summary>EVE no longer accepts the sign-in.</summary>
    public bool IsLost => signIn.IsLost(_now.Id);

    public string SignInText => IsLost ? Strings.SignInAgain : Strings.SignedIn;

    /// <summary>The available sign-in action: sign the character in, or change their permissions. Null without internet access.</summary>
    public string? SignInAction => !signIn.HasInternet ? null : IsSignedIn && !IsLost ? Strings.ChangePermissions : Strings.SignIn;

    public bool IsActive => live.Active == Name;

    public string ActiveText => IsPinned ? $"{Strings.ActiveCharacter} ({Strings.Pinned})" : Strings.ActiveCharacter;

    public bool HasWarning => live.HasWarning(Name);

    /// <summary>What is known about the character. The same list as before if nothing in it has changed, so that the view stays as it is.</summary>
    public ImmutableArray<Fact> Facts => _facts = Keep(_facts, FindFacts());

    /// <summary>The permissions the character granted at sign-in. Empty if they are not signed in.</summary>
    public ImmutableArray<CharacterPermission> Permissions => _permissions = Keep(_permissions, FindPermissions());

    public bool HasPermissions => !Permissions.IsEmpty;

    /// <summary>Whether this character stays active.</summary>
    public bool IsPinned
    {
        get => live.Pinned == Name;
        set
        {
            if (value != IsPinned)
            {
                live.Pin(value ? Name : null);
            }
        }
    }

    public string PinText => Strings.Format(Strings.PinCharacter, Name);

    public bool DangerZone
    {
        get => Settings.DangerZone;
        set => Change(Settings with { DangerZone = value });
    }

    // A number box gives null when it is empty.
    public decimal? DangerJumps
    {
        get => Settings.DangerJumps;
        set
        {
            if (value is { } jumps)
            {
                Change(Settings with { DangerJumps = (int)Math.Clamp(jumps, 0, CharacterSettings.MaxJumps) });
            }
        }
    }

    /// <summary>Whether this character can trigger alerts.</summary>
    public bool Alerts
    {
        get => Settings.Alerts;
        set => Change(Settings with { Alerts = value });
    }

    /// <summary>Whether the character has their own jump ship and skill. These start as the shared values; after that, the player's earlier choice is restored.</summary>
    public bool HasOwnShip
    {
        get => Settings.Jumps is not null;
        set => Change(Settings.WithOwnJumps(value, SharedJumps));
    }

    // For two buttons. A button being released is ignored: that also happens when the page switches to another character.
    public bool IsSharedShip
    {
        get => !HasOwnShip;
        set => HasOwnShip = !value && HasOwnShip;
    }

    public bool IsOwnShip
    {
        get => HasOwnShip;
        set => HasOwnShip = value || HasOwnShip;
    }

    public string OwnShipText => Strings.Format(Strings.OwnShipFor, Name);

    public string SharedShipText => Strings.Format(Strings.SameAsAll, Strings.Format(Strings.ShipAndSkill, TravelText.Of(SharedJumps.Ship), SharedJumps.Skill));

    public IReadOnlyList<Choice<JumpClass>> Ships => choices.Ships;

    public Choice<JumpClass>? Ship
    {
        get => Ships.First(choice => choice.Value == Jumps.Ship);
        set
        {
            // A box sets null when it is removed. That is not a choice by the player.
            if (value is not null && HasOwnShip)
            {
                Change(Settings with { Jumps = Jumps with { Ship = value.Value } });
            }
        }
    }

    public decimal? Skill
    {
        get => Jumps.Skill;
        set
        {
            if (value is { } skill && HasOwnShip)
            {
                Change(Settings with { Jumps = Jumps with { Skill = (int)Math.Clamp(skill, 0, JumpDrive.BestSkill) } });
            }
        }
    }

    /// <summary>The same, for route options.</summary>
    public bool HasOwnRouteOptions
    {
        get => Settings.RouteOptions is not null;
        set => Change(Settings.WithOwnRouteOptions(value, SharedRouteOptions));
    }

    // For two buttons. A button being released is ignored: that also happens when the page switches to another character.
    public bool UsesSharedRouteOptions
    {
        get => !HasOwnRouteOptions;
        set => HasOwnRouteOptions = !value && HasOwnRouteOptions;
    }

    public bool UsesOwnRouteOptions
    {
        get => HasOwnRouteOptions;
        set => HasOwnRouteOptions = value || HasOwnRouteOptions;
    }

    public string OwnRouteOptionsText => Strings.Format(Strings.OwnWayFor, Name);

    public string SharedRouteOptionsText => Strings.Format(Strings.SameAsAll, TravelText.Of(SharedRouteOptions.Mode));

    public IReadOnlyList<Choice<RouteMode>> Modes => choices.Modes;

    public Choice<RouteMode>? Mode
    {
        get => Modes.First(choice => choice.Value == RouteOptions.Mode);
        set
        {
            if (value is not null)
            {
                ChangeRouteOptions(options => options with { Mode = value.Value });
            }
        }
    }

    public IReadOnlyList<Choice<HoleSize>> Sizes => choices.Sizes;

    /// <summary>The size of ship that must fit through a wormhole.</summary>
    public Choice<HoleSize>? Size
    {
        get => Sizes.First(choice => choice.Value == RouteOptions.Ship);
        set
        {
            if (value is not null)
            {
                ChangeRouteOptions(options => options with { Ship = value.Value });
            }
        }
    }

    public bool AroundDanger
    {
        get => RouteOptions.AroundDanger;
        set => ChangeRouteOptions(options => options with { AroundDanger = value });
    }

    public bool Bridges
    {
        get => RouteOptions.Bridges;
        set => ChangeRouteOptions(options => options with { Bridges = value });
    }

    public bool Thera
    {
        get => RouteOptions.Thera;
        set => ChangeRouteOptions(options => options with { Thera = value });
    }

    public bool Turnur
    {
        get => RouteOptions.Turnur;
        set => ChangeRouteOptions(options => options with { Turnur = value });
    }

    public bool Zarzakh
    {
        get => RouteOptions.Zarzakh;
        set => ChangeRouteOptions(options => options with { Zarzakh = value });
    }

    public bool HasOverlays => overlays is not null;

    /// <summary>Whether the overlay tied to this character is open.</summary>
    public bool HasOverlay
    {
        get => overlays?.IsOpen(Name) == true;
        set
        {
            if (overlays is not null && value != HasOverlay)
            {
                overlays.Toggle(Name);
            }
        }
    }

    public static decimal MaxJumps => CharacterSettings.MaxJumps;

    public static decimal BestSkill => JumpDrive.BestSkill;

    private CharacterSettings Settings => live.SettingsOf(Name);

    private TravelSettings Shared => settings.Current.Travel;

    private OwnJumps SharedJumps => new(Shared.Jumps.Ship, Shared.Jumps.Skill, Shared.Jumps.Fuel);

    private OwnJumps Jumps => Settings.Jumps ?? SharedJumps;

    private RouteOptions SharedRouteOptions => Shared.Own;

    private RouteOptions RouteOptions => Settings.RouteOptions ?? SharedRouteOptions;

    public void Update(Character character)
    {
        _now = character;
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Called when the character's route may have changed.</summary>
    internal void LookAtRoute()
    {
        OnPropertyChanged(nameof(Facts));
        OnPropertyChanged(nameof(HasRoute));
    }

    /// <summary>Makes this the active character, and has the map follow them from now on.</summary>
    [RelayCommand]
    private void Follow()
    {
        live.Activate(Name);
        if (_now.System is { } system)
        {
            navigation.Select(system);
        }

        maps.Map(maps.Active).IsFollowing = true;
    }

    [RelayCommand]
    private void ClearWarning() => live.ClearWarning(Name);

    [RelayCommand]
    private Task SignOut() => _now.Id is { } id ? signIn.SignOutAsync(id) : Task.CompletedTask;

    [RelayCommand]
    private void ShowSignIn() => navigation.ShowCharacters(CharacterWindowViewModel.SignInPage);

    [RelayCommand]
    private void ShowPlace()
    {
        if (_now.System is { } system)
        {
            navigation.ShowSystem(system);
        }
    }

    [RelayCommand]
    private void ShowPermissions() => Tab = CharacterTab.Permissions;

    [RelayCommand]
    private void SetDestination()
    {
        if (navigation.Selected is { } system)
        {
            travel.Routes.SetDestination(system, Name);
        }
    }

    [RelayCommand]
    private void AddWaypoint()
    {
        if (navigation.Selected is { } system)
        {
            travel.Routes.AddStop(system, Name);
        }
    }

    [RelayCommand]
    private void ClearRoute() => travel.Routes.Clear(Name);

    [RelayCommand]
    private Task Copy(string text) => actions.CopyAsync(text);

    private static ImmutableArray<T> Keep<T>(ImmutableArray<T> before, ImmutableArray<T> now) => before.SequenceEqual(now) ? before : now;

    private ImmutableArray<Fact> FindFacts()
    {
        var facts = ImmutableArray.CreateBuilder<Fact>();
        facts.Add(new(Strings.OrderName, Name, Name));
        if (_now.Id is { } id)
        {
            facts.Add(new(Strings.CharacterNumber, id.ToString(), id.ToString()));
            if (world.AffiliationOf(id) is { } affiliation)
            {
                facts.Add(new(Strings.OrderCorporation, world.NameOf(affiliation.Corporation.Value) ?? Strings.UnknownName));
                if (affiliation.Alliance is { } alliance)
                {
                    facts.Add(new(Strings.OrderAlliance, world.NameOf(alliance) ?? Strings.UnknownName) { Mark = NameMark.Of(situation, alliance, world.NameOf(alliance)) });
                }
            }
        }

        facts.Add(new(Strings.CharacterSignIn, SignInStatus.Text));
        facts.Add(new(Strings.EveClient, ClientStatus.Text));
        facts.Add(new(Strings.CharacterPlace, Location));
        if (Home is { } home)
        {
            facts.Add(new(Strings.HomeStation, home.Title, home.Title));
        }

        if (LastUpdate is { } updated)
        {
            facts.Add(new(Strings.LastUpdate, updated));
        }

        if (travel.Routes.StopsOf(Name) is [.., var last])
        {
            var route = travel.RouteOf(Name);
            facts.Add(new(Strings.CharacterDestination, route.Jumps > 0 ? $"{maps.Name(last)} · {Strings.Format(Strings.JumpsCount, route.Jumps)}" : maps.Name(last)));
        }

        facts.Add(new(Strings.Tracking, TrackingStatus.Text));
        return facts.ToImmutable();
    }

    private ImmutableArray<CharacterPermission> FindPermissions()
    {
        if (_now.Id is not { } id || !IsSignedIn)
        {
            return [];
        }

        var allowed = signIn.PermissionsOf(id);
        return
        [
            Say(Strings.ScopePlace, Strings.PermissionPlace, [.. Scopes.Always]), Say(Strings.ScopeContacts, Strings.PermissionContacts, [.. Scopes.Standings]),
            Say(Strings.ScopeWaypoints, Strings.SignInWaypoints, Scopes.Waypoints), Say(Strings.BridgesTitle, Strings.SignInStructures, [.. Scopes.Structures]),
            Say(Strings.PanelFleet, Strings.SignInFleet, Scopes.Fleet), Say(Strings.ScopeClones, Strings.SignInClones, [.. Scopes.Clones]),
        ];

        CharacterPermission Say(string name, string about, params string[] scopes) => new(name, about,
            allowed is null ? PermissionState.Unknown : !scopes.All(allowed.Contains) ? PermissionState.Missing : IsLost ? PermissionState.Expired : PermissionState.Allowed);
    }

    private void ChangeRouteOptions(Func<RouteOptions, RouteOptions> change)
    {
        if (HasOwnRouteOptions)
        {
            Change(Settings with { RouteOptions = change(RouteOptions) });
        }
    }

    private void Change(CharacterSettings changed)
    {
        if (changed != Settings)
        {
            settings.ChangeCharacter(Name, _ => changed);
            OnPropertyChanged(string.Empty);
        }
    }
}
