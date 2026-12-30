using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Travel;

namespace SMTx.App.Characters;

/// <summary>The page with all characters below each other.</summary>
public sealed class EveryoneViewModel(CharacterWindowViewModel window) : ObservableObject
{
    public CharacterWindowViewModel Window => window;
}

/// <summary>Some of the characters, below a heading.</summary>
public sealed class CharacterGroup(string name, Func<ObservableObject> selected, Action<CharacterItem> select) : ObservableObject
{
    public string Name => name;

    public ImmutableArray<CharacterItem> Items { get; private set; } = [];

    public int Count => Items.Length;

    public bool HasItems => Count > 0;

    /// <summary>Null while the page on show is not of somebody in here.</summary>
    public CharacterItem? Selected
    {
        get => selected() is CharacterItem item && Items.Contains(item) ? item : null;
        set
        {
            // A list box sets null while its items change. That is not a choice.
            if (value is not null)
            {
                select(value);
            }
        }
    }

    internal void Show(ImmutableArray<CharacterItem> items)
    {
        if (!Items.SequenceEqual(items))
        {
            Items = items;
            OnPropertyChanged(string.Empty);
            LookAtSelection(); // the list box forgot it with its old items
        }
    }

    internal void LookAtSelection() => OnPropertyChanged(nameof(Selected));
}

/// <summary>Everything about the characters: a page for each, with what is known and what the player chose for them, one with all of them, and one for signing in.</summary>
public sealed partial class CharacterWindowViewModel : ObservableObject, ISideWindow, IDisposable
{
    /// <summary>Asks for the page where characters sign in, or for the one with everybody. No character has these names.</summary>
    public const string SignInPage = "", EveryonePage = "*";

    private readonly CharacterList _list;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly RouteService _routes;
    private readonly Navigation _navigation;
    private readonly SettingsService _settings;
    private IDisposable? _use;
    private bool _wasOpen;

    public CharacterWindowViewModel(CharacterList list, SignInViewModel signIn, LiveData live, WorldData world, RouteService routes, Navigation navigation, SettingsService settings)
    {
        (_list, SignIn, _live, _world, _routes, _navigation, _settings) = (list, signIn, live, world, routes, navigation, settings);
        Everyone = new EveryoneViewModel(this);
        SignedIn = Group(Strings.SignedIn);
        Others = Group(Strings.OtherCharacters);
        Filters =
        [
            new(CharacterFilter.All, Strings.AllCharacters), new(CharacterFilter.SignedIn, Strings.SignedIn),
            new(CharacterFilter.Running, Strings.ClientRunning), new(CharacterFilter.Attention, Strings.NeedsAttention),
        ];
        Filter = Filters[0];
        Selected = signIn;
        list.Changed += OnListChanged;
        live.Ticked += Look;
        routes.Changed += OnRoutesChanged;
        navigation.CharactersRequested += Open;
        navigation.SelectionChanged += OnSelectionChanged;
        OnListChanged();

        CharacterGroup Group(string name) => new(name, () => Selected, item => Selected = item);
    }

    public event Action? Requested;

    public string Title { get; } = $"{Strings.PanelCharacters} - {Strings.AppName}";

    public SignInViewModel SignIn { get; }

    public EveryoneViewModel Everyone { get; }

    /// <summary>Everybody who has a page, whatever the search and the filter leave out.</summary>
    public ImmutableArray<CharacterItem> Characters { get; private set; } = [];

    // What the list shows. The names of the groups say what is in them.
    public CharacterGroup SignedIn { get; }

    public CharacterGroup Others { get; }

    /// <summary>A part of a name, or of the system where somebody is.</summary>
    public string Search
    {
        get;
        set
        {
            if (SetProperty(ref field, value ?? ""))
            {
                Sift();
            }
        }
    } = "";

    public IReadOnlyList<Choice<CharacterFilter>> Filters { get; }

    public Choice<CharacterFilter> Filter
    {
        get;
        set
        {
            if (value is not null && SetProperty(ref field, value))
            {
                Sift();
            }
        }
    }

    /// <summary>Why the list is empty. Null if it is not.</summary>
    public string? Nobody => SignedIn.HasItems || Others.HasItems ? null : _list.Items.IsEmpty ? Strings.NoCharacters : Strings.NoCharacterFits;

    public ObservableObject Selected
    {
        get;
        set
        {
            // A list box sets null while its items change. That is not a choice.
            if (value is not null && value != field)
            {
                field = value;
                TellSelected();
            }
        }
    }

    /// <summary>The character on show. Null for the other pages.</summary>
    public CharacterItem? SelectedCharacter
    {
        get => Selected as CharacterItem;
        set => Selected = value!;
    }

    public bool IsEveryone => Selected == Everyone;

    public bool IsSignIn => Selected == SignIn;

    /// <summary>What to ask <see cref="Open"/> for to come back to this page.</summary>
    public string SelectedId => IsEveryone ? EveryonePage : SelectedCharacter?.Name ?? SignInPage;

    public bool IsOpen { get; private set; }

    /// <param name="page">The name of a character, <see cref="SignInPage"/> or <see cref="EveryonePage"/>. Null for the one that was shown last, and at first for the active character.</param>
    public void Open(string? page)
    {
        Selected = page switch
        {
            SignInPage => SignIn,
            EveryonePage => Everyone,
            _ => _list.Items.FirstOrDefault(item => item.Name == page) ?? (page is null && !_wasOpen ? _list.Active : null) ?? Selected,
        };
        (IsOpen, _wasOpen) = (true, true);
        _use ??= _world.Use(WorldParts.Affiliations | WorldParts.Clones | WorldParts.Standings);
        Look();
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
        _live.Ticked -= Look;
        _routes.Changed -= OnRoutesChanged;
        _navigation.CharactersRequested -= Open;
        _navigation.SelectionChanged -= OnSelectionChanged;
    }

    [RelayCommand]
    private void ShowEveryone() => Selected = Everyone;

    [RelayCommand]
    private void ShowSignIn() => Selected = SignIn;

    [RelayCommand]
    private void Show(CharacterItem character) => Selected = character;

    private void OnListChanged()
    {
        ImmutableArray<CharacterItem> characters = _list.Items;
        bool changed = !characters.SequenceEqual(Characters);
        if (changed)
        {
            Characters = characters;
            OnPropertyChanged(nameof(Characters));
        }

        Sift();
        if (SelectedCharacter is { } shown && !characters.Contains(shown))
        {
            Selected = _list.Active ?? characters.FirstOrDefault() as ObservableObject ?? SignIn;
        }
        else if (changed)
        {
            TellSelected(); // the box forgot it with its old items
        }
    }

    /// <summary>Puts those who fit the search and the filter into their groups. Asks nobody for anything.</summary>
    private void Sift()
    {
        string search = Search.Trim();
        var fitting = Characters.Where(item => Filter.Value switch
        {
            CharacterFilter.SignedIn => item.IsSignedIn,
            CharacterFilter.Running => item.Client == ClientState.Running,
            CharacterFilter.Attention => item.NeedsAttention,
            _ => true,
        } && (item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) || item.Location.Contains(search, StringComparison.CurrentCultureIgnoreCase))).ToList();
        SignedIn.Show([.. fitting.Where(item => item.IsSignedIn)]);
        Others.Show([.. fitting.Where(item => !item.IsSignedIn)]);
        OnPropertyChanged(nameof(Nobody));
    }

    private void TellSelected()
    {
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(SelectedCharacter));
        OnPropertyChanged(nameof(IsEveryone));
        OnPropertyChanged(nameof(IsSignIn));
        foreach (var group in new[] { SignedIn, Others })
        {
            group.LookAtSelection();
        }
    }

    private void Look()
    {
        if (IsOpen)
        {
            foreach (var item in Characters)
            {
                item.Look();
            }
        }
    }

    private void OnRoutesChanged()
    {
        if (IsOpen)
        {
            SelectedCharacter?.LookAtRoute();
        }
    }

    private void OnSelectionChanged()
    {
        if (IsOpen)
        {
            SelectedCharacter?.LookAtSelection();
        }
    }
}
