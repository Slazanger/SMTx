using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.World;

namespace SMTx.App.Characters;

// How a character is doing, for the list, the heading of the page and the summary.
public sealed partial class CharacterItem
{
    private (bool IsFollowed, string? Update) _looked;

    /// <summary>Only where they are.</summary>
    public string Location => _now.SystemIn(maps);

    /// <summary>The system and its region.</summary>
    public string Whereabouts => _now.System is { } system ? $"{Location} · {maps.Data[maps.Data[system].Region].Name.In(maps.Language)}" : Location;

    /// <summary>They are somewhere that a map can show.</summary>
    public bool HasLocation => _now.System is not null;

    public SignInState SignIn => !IsSignedIn ? SignInState.None : IsLost ? SignInState.Expired : signIn.IsUnanswered(_now.Id!.Value) ? SignInState.Unavailable : SignInState.SignedIn;

    /// <summary>Somebody who only signed in may play on another computer. Then only EVE can say that their client is closed.</summary>
    public ClientState Client => _now.IsOnline ? ClientState.Running
        : _now.LastSeen == default && !(_now.Id is { } id && signIn.KnowsPresenceOf(id)) ? ClientState.Unknown : ClientState.Closed;

    public Status SignInStatus => SignIn switch
    {
        SignInState.SignedIn => new(Strings.SignedIn, Icons.Key, StatusTone.Good),
        SignInState.Expired => new(Strings.SignInAgain, Icons.Alerts, StatusTone.Attention),
        SignInState.Unavailable => new(Strings.SignInNoAnswer, Icons.SourceStale, StatusTone.Error),
        _ => new(Strings.NotSignedIn, Icons.KeyOff, StatusTone.Idle),
    };

    public Status ClientStatus => Client switch
    {
        ClientState.Running => new(Strings.ClientRunning, Icons.ClientRunning, StatusTone.Good),
        ClientState.Closed => new(Strings.ClientClosed, Icons.ClientClosed, StatusTone.Idle),
        _ => new(Strings.ClientUnknown, Icons.ClientUnknown, StatusTone.Idle),
    };

    public Status TrackingStatus => IsFollowed ? new(WithPin(Strings.TrackingFollowed), Icons.Locate, StatusTone.Good)
        : IsActive ? new(WithPin(Strings.TrackingActive), Icons.Locate, StatusTone.Idle)
        : new(WithPin(Strings.TrackingNone), Icons.SourceOff, StatusTone.Idle);

    public Status AlertStatus => Status.Switch(Alerts);

    public Status OverlayStatus => Status.Switch(HasOverlay);

    public Status DangerStatus => Status.Switch(DangerZone) with { Text = DangerZone ? Strings.Format(Strings.JumpsCount, Settings.DangerJumps) : Strings.SwitchedOff };

    /// <summary>Everything the row in the list shows with icons.</summary>
    public string Summary => string.Join("\n", new[] { Name, Location, SignInStatus.Text, ClientStatus.Text, TrackingStatus.Text, HasWarning ? Strings.CharacterWarned : null }.OfType<string>());

    /// <summary>The map on show moves along with them. Turning it off leaves them the active one.</summary>
    public bool IsFollowed
    {
        get => IsActive && maps.Map(maps.Active).IsFollowing;
        set
        {
            if (value == IsFollowed)
            {
                return;
            }

            if (value)
            {
                Follow();
            }
            else
            {
                maps.Map(maps.Active).IsFollowing = false;
            }

            Look();
        }
    }

    /// <summary>When the logs or EVE last told something about them. Null if they never did.</summary>
    public string? LastUpdate
    {
        get
        {
            var time = _now.LastSeen;
            if (_now.Id is { } id && signIn.LocatedAt(id) is { } located && located > time)
            {
                time = located;
            }

            return time == default ? null : $"{Strings.Format(Strings.TimeAgo, WorldText.Length(live.Now > time ? live.Now - time : TimeSpan.Zero))} · {Strings.Format(Strings.EveTime, WorldText.Eve(time))}";
        }
    }

    /// <summary>Something here is for the player to do.</summary>
    public bool NeedsAttention => HasWarning || SignIn is SignInState.Expired or SignInState.Unavailable;

    /// <summary>What that is. Null if there is nothing.</summary>
    public string? Attention => SignIn is SignInState.Expired or SignInState.Unavailable ? SignInStatus.Text : HasWarning ? Strings.CharacterWarned : null;

    /// <summary>Another sign-in would help.</summary>
    public bool CanSignInAgain => IsLost && signIn.HasInternet;

    /// <summary>How they find their way, and whether that is their own.</summary>
    public string WayInUse => HasOwnWay ? Strings.Format(Strings.OwnValue, Mode?.Name) : SharedWayText;

    public string ShipInUse => HasOwnShip ? Strings.Format(Strings.OwnValue, Strings.Format(Strings.ShipAndSkill, Ship?.Name, Jumps.Skill)) : SharedShipText;

    public string PermissionsText => Strings.Format(Strings.PermissionsCount, Permissions.Count(permission => permission.State == PermissionState.Allowed), Permissions.Length);

    public bool HasSelectedSystem => navigation.Selected is not null;

    // The system is the one that every panel has selected.
    public string DestinationText => HasSelectedSystem ? $"{Strings.SetDestination}: {actions.Name}" : Strings.SetDestination;

    public string WaypointText => HasSelectedSystem ? $"{Strings.AddWaypoint}: {actions.Name}" : Strings.AddWaypoint;

    public bool HasRoute => travel.Routes.HasStops(Name);

    /// <summary>The part of the page on show, which is the same for every character. All parts read the same data, so another one asks for nothing.</summary>
    public CharacterTab Tab
    {
        get => (settings.Current.CharacterWindow ?? new()).Tab;
        set
        {
            if (value != Tab)
            {
                settings.Change(s => s with { CharacterWindow = (s.CharacterWindow ?? new()) with { Tab = value } });
                foreach (string name in new[] { nameof(Tab), nameof(IsOverview), nameof(IsMap), nameof(IsNavigation), nameof(IsClones), nameof(IsPermissions) })
                {
                    OnPropertyChanged(name);
                }
            }
        }
    }

    // For the buttons. One that goes up says nothing: the one that goes down does.
    public bool IsOverview
    {
        get => Tab == CharacterTab.Overview;
        set => Tab = value ? CharacterTab.Overview : Tab;
    }

    public bool IsMap
    {
        get => Tab == CharacterTab.Map;
        set => Tab = value ? CharacterTab.Map : Tab;
    }

    public bool IsNavigation
    {
        get => Tab == CharacterTab.Navigation;
        set => Tab = value ? CharacterTab.Navigation : Tab;
    }

    public bool IsClones
    {
        get => Tab == CharacterTab.Clones;
        set => Tab = value ? CharacterTab.Clones : Tab;
    }

    public bool IsPermissions
    {
        get => Tab == CharacterTab.Permissions;
        set => Tab = value ? CharacterTab.Permissions : Tab;
    }

    /// <summary>What a screen reader says.</summary>
    public override string ToString() => Name;

    /// <summary>Nobody tells when the player moves the map away, or when a minute has passed.</summary>
    internal void Look()
    {
        var now = (IsFollowed, LastUpdate);
        if (now != _looked)
        {
            _looked = now;
            foreach (string name in new[] { nameof(IsFollowed), nameof(TrackingStatus), nameof(LastUpdate), nameof(LastCloneJump), nameof(Summary), nameof(Facts) })
            {
                OnPropertyChanged(name);
            }
        }
    }

    /// <summary>Another system is selected.</summary>
    internal void LookAtSelection()
    {
        OnPropertyChanged(nameof(HasSelectedSystem));
        OnPropertyChanged(nameof(DestinationText));
        OnPropertyChanged(nameof(WaypointText));
    }

    private string WithPin(string text) => IsPinned ? $"{text} ({Strings.Pinned})" : text;
}
