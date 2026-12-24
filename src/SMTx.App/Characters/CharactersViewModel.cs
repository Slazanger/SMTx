using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Characters;
using SMTx.Eve.SignIn;

namespace SMTx.App.Characters;

/// <summary>One of the player's characters.</summary>
public sealed partial class CharacterItem(Character character, LiveData live, WorldData world, SignInService signIn, MapWorkspace maps, Navigation navigation, SettingsService settings) : ObservableObject
{
    private Character _now = character;

    public string Name => _now.Name;

    /// <summary>Where they are, and whether their client runs.</summary>
    public string Place => $"{PlaceName} · {(_now.IsOnline ? Strings.Online : Strings.Offline)}";

    /// <summary>Null while there is none, or for somebody whose number is not known.</summary>
    public byte[]? Portrait => _now.Id is { } id ? world.PortraitOf(id) : null;

    public bool IsSignedIn => signIn.IsSignedIn(_now.Id);

    /// <summary>EVE no longer accepts the sign-in.</summary>
    public bool IsLost => signIn.IsLost(_now.Id);

    public string SignInText => IsLost ? Strings.SignInAgain : Strings.SignedIn;

    public bool IsActive => live.Active == Name;

    public bool HasWarning => live.HasWarning(Name);

    public bool DangerZone
    {
        get => Settings.DangerZone;
        set => Change(Settings with { DangerZone = value });
    }

    // A number box gives null while it is empty.
    public decimal? DangerJumps
    {
        get => Settings.DangerJumps;
        set
        {
            if (value is { } jumps)
            {
                Change(Settings with { DangerJumps = (int)Math.Clamp(jumps, 0, CharacterSettings.MostJumps) });
            }
        }
    }

    public static decimal MostJumps => CharacterSettings.MostJumps;

    private CharacterSettings Settings => live.SettingsOf(Name);

    private string PlaceName => _now.System is { } system ? maps.Data[system].Name.In(maps.Language) : _now.Place ?? Strings.PlaceUnknown;

    public void Update(Character character)
    {
        _now = character;
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Makes this the active character, and the map follow it from now on.</summary>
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

    private void Change(CharacterSettings changed)
    {
        if (changed != Settings)
        {
            settings.Change(s => s with { Characters = new Dictionary<string, CharacterSettings>(s.Characters ?? new Dictionary<string, CharacterSettings>()) { [Name] = changed } });
            OnPropertyChanged(string.Empty);
        }
    }
}

/// <summary>Every character whose client was seen or that signed in, with the danger zone of each.</summary>
public sealed partial class CharactersViewModel : PanelViewModel
{
    public const string PanelId = "characters";

    private readonly LiveData _live;
    private readonly SignInService _signIn;
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;
    private readonly Func<Character, CharacterItem> _make;

    public CharactersViewModel(string id, LiveData live, WorldData world, SignInService signIn, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services)
        : base(id)
    {
        (_live, _signIn, _settings, _services) = (live, signIn, settings, services);
        _make = character => new CharacterItem(character, live, world, signIn, maps, navigation, settings);
        live.CharactersChanged += Refresh;
        signIn.Changed += Refresh;
        world.Changed += OnWorldChanged;
        OnDispose(() =>
        {
            live.CharactersChanged -= Refresh;
            signIn.Changed -= Refresh;
            world.Changed -= OnWorldChanged;
        });
        Refresh();
    }

    public static PanelInfo Info(LiveData live, WorldData world, SignInService signIn, MapWorkspace maps, Navigation navigation, SettingsService settings, ISystemServices services) => new(
        PanelId, () => Strings.PanelCharacters, Icons.Characters, id => new CharactersViewModel(id, live, world, signIn, maps, navigation, settings, services));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial ImmutableArray<CharacterItem> Items { get; private set; } = [];

    public bool IsEmpty => Items.IsEmpty;

    public bool HasInternet => _signIn.HasInternet;

    public bool HasClient => _signIn.HasClient;

    /// <summary>Whether the player has to bring a client ID, because this build came without one.</summary>
    public bool AsksForClient => !_signIn.HasBuiltInClient;

    public bool NeedsClient => HasInternet && !HasClient;

    public bool CanSignIn => HasInternet && HasClient && !IsWaiting;

    /// <summary>The player is in the browser now.</summary>
    public bool IsWaiting => _signIn.IsWaiting;

    public string? Problem => _signIn.Problem;

    /// <summary>What EVE has to know about the player's application.</summary>
    public static string ClientHint => Strings.Format(Strings.ClientHint, SsoClient.Callback);

    public string Client
    {
        get => SignIn.Client ?? "";
        set => Change(SignIn with { Client = string.IsNullOrWhiteSpace(value) ? null : value.Trim() });
    }

    public bool Contacts
    {
        get => SignIn.Contacts;
        set => Change(SignIn with { Contacts = value });
    }

    public bool Waypoints
    {
        get => SignIn.Waypoints;
        set => Change(SignIn with { Waypoints = value });
    }

    public bool Structures
    {
        get => SignIn.Structures;
        set => Change(SignIn with { Structures = value });
    }

    public bool Fleet
    {
        get => SignIn.Fleet;
        set => Change(SignIn with { Fleet = value });
    }

    private SignInSettings SignIn => _settings.Current.SignIn ?? new();

    [RelayCommand]
    private Task StartSignIn() => _signIn.SignInAsync();

    [RelayCommand]
    private void CancelSignIn() => _signIn.Cancel();

    [RelayCommand]
    private Task OpenDevelopers() => _services.OpenAsync(new Uri("https://developers.eveonline.com/applications"));

    private void Change(SignInSettings changed)
    {
        if (changed != SignIn)
        {
            _settings.Change(s => s with { SignIn = changed });
            OnPropertyChanged(string.Empty);
        }
    }

    private void OnWorldChanged(WorldParts parts)
    {
        // Portraits come with the names.
        if (IsShown && parts.HasFlag(WorldParts.Names))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        // The items stay the same, so that a box the player is typing in does not go away.
        var characters = _live.Characters;
        if (!Items.Select(item => item.Name).SequenceEqual(characters.Select(character => character.Name)))
        {
            Items = [.. characters.Select(character => Items.FirstOrDefault(item => item.Name == character.Name) ?? _make(character))];
        }

        foreach (var (item, character) in Items.Zip(characters))
        {
            item.Update(character);
        }

        OnPropertyChanged(string.Empty);
    }
}
