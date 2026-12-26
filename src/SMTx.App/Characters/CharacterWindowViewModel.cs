using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.App.Travel;

namespace SMTx.App.Characters;

/// <summary>Everything about the characters: a page for each, with what is known and what the player chose for them, and one for signing in.</summary>
public sealed class CharacterWindowViewModel : ObservableObject, ISideWindow, IDisposable
{
    /// <summary>Asks for the page where characters sign in. No character has an empty name.</summary>
    public const string SignInPage = "";

    private readonly CharacterList _list;
    private readonly WorldData _world;
    private readonly RouteService _routes;
    private readonly Navigation _navigation;
    private IDisposable? _use;
    private ImmutableArray<CharacterItem> _shown;
    private bool _wasOpen;

    public CharacterWindowViewModel(CharacterList list, SignInViewModel signIn, WorldData world, RouteService routes, Navigation navigation)
    {
        (_list, SignIn, _world, _routes, _navigation) = (list, signIn, world, routes, navigation);
        Selected = signIn;
        list.Changed += OnListChanged;
        routes.Changed += OnRoutesChanged;
        navigation.CharactersRequested += Open;
        OnListChanged();
    }

    public event Action? Requested;

    public string Title { get; } = $"{Strings.PanelCharacters} - {Strings.AppName}";

    public SignInViewModel SignIn { get; }

    /// <summary>The characters, and the sign-in after them.</summary>
    public IReadOnlyList<ObservableObject> Pages { get; private set; } = [];

    public ObservableObject Selected
    {
        get;
        set
        {
            // A list box sets null while its items change. That is not a choice.
            if (value is not null && value != field)
            {
                field = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>What to ask <see cref="Open"/> for to come back to this page.</summary>
    public string SelectedId => (Selected as CharacterItem)?.Name ?? SignInPage;

    public bool IsOpen { get; private set; }

    /// <param name="page">The name of a character or <see cref="SignInPage"/>. Null for the one that was shown last, and at first for the active character.</param>
    public void Open(string? page)
    {
        Selected = page == SignInPage ? SignIn
            : _list.Items.FirstOrDefault(item => item.Name == page) ?? (page is null && !_wasOpen ? _list.Active : null) ?? Selected;
        (IsOpen, _wasOpen) = (true, true);
        _use ??= _world.Use(WorldParts.Affiliations);
        Requested?.Invoke();
    }

    public void Close()
    {
        IsOpen = false;
        _use?.Dispose();
        _use = null;
    }

    public void Dispose()
    {
        Close();
        _list.Changed -= OnListChanged;
        _routes.Changed -= OnRoutesChanged;
        _navigation.CharactersRequested -= Open;
    }

    private void OnListChanged()
    {
        if (_shown == _list.Items)
        {
            return;
        }

        _shown = _list.Items;
        Pages = [.. _shown, SignIn];
        OnPropertyChanged(nameof(Pages));
        if (Pages.Contains(Selected))
        {
            OnPropertyChanged(nameof(Selected)); // the list box forgot it with its old items
        }
        else
        {
            Selected = _list.Active ?? Pages[0];
        }
    }

    private void OnRoutesChanged()
    {
        if (IsOpen)
        {
            (Selected as CharacterItem)?.LookAtRoute();
        }
    }
}
