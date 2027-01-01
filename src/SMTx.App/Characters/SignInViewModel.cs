using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Eve.SignIn;

namespace SMTx.App.Characters;

/// <summary>Signs characters in at EVE, and sets which permissions they are asked for.</summary>
public sealed partial class SignInViewModel : ObservableObject, IDisposable
{
    private readonly SignInService _signIn;
    private readonly SettingsService _settings;
    private readonly ISystemServices _services;

    public SignInViewModel(SignInService signIn, SettingsService settings, ISystemServices services)
    {
        (_signIn, _settings, _services) = (signIn, settings, services);
        signIn.Changed += OnChanged;
    }

    public bool HasInternet => _signIn.HasInternet;

    public bool HasClient => _signIn.HasClient;

    /// <summary>Whether the player has to supply a client ID, because this build does not include one.</summary>
    public bool AsksForClient => !_signIn.HasBuiltInClient;

    public bool NeedsClient => HasInternet && !HasClient;

    public bool CanSignIn => HasInternet && HasClient && !IsWaiting;

    /// <summary>Whether the player is currently signing in in the browser.</summary>
    public bool IsWaiting => _signIn.IsWaiting;

    public string? Problem => _signIn.Problem;

    /// <summary>What the player's application needs to have registered at EVE.</summary>
    public string ClientHint => Strings.Format(Strings.ClientHint, _signIn.Callback);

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

    public bool Clones
    {
        get => SignIn.Clones;
        set => Change(SignIn with { Clones = value });
    }

    private SignInSettings SignIn => _settings.Current.SignIn;

    public void Dispose() => _signIn.Changed -= OnChanged;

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
            OnChanged();
        }
    }

    private void OnChanged() => OnPropertyChanged(string.Empty);
}
