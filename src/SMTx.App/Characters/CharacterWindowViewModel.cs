using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.App.Travel;

namespace SMTx.App.Characters;

/// <summary>The page that lists all characters one below the other.</summary>
public sealed class EveryoneViewModel(CharacterWindowViewModel window) : ObservableObject
{
    public CharacterWindowViewModel Window => window;
}

/// <summary>A group of characters under a heading.</summary>
public sealed class CharacterGroup(string name, Func<ObservableObject> selected, Action<CharacterItem> select) : ObservableObject
{
    public string Name => name;

    public ImmutableArray<CharacterItem> Items { get; private set; } = [];

    public int Count => Items.Length;

    public bool HasItems => Count > 0;

    /// <summary>Null while the page shown does not belong to a character in this group.</summary>
    public CharacterItem? Selected
    {
        get => selected() is CharacterItem item && Items.Contains(item) ? item : null;
        set
        {
            // A list box sets null while its items change. That is not a choice by the player.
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
            LookAtSelection(); // the list box lost its selection along with its old items
        }
    }

    internal void LookAtSelection() => OnPropertyChanged(nameof(Selected));
}

/// <summary>Everything about the characters: a page for each, with what is known and the player's settings for them, one page for all of them, and one for
/// signing in.</summary>
public sealed partial class CharacterWindowViewModel : ObservableObject, ISideWindow, IDisposable
{
    /// <summary>Requests the sign-in page, or the page with all characters. No character can have these names.</summary>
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

    /// <summary>Every character with a page, regardless of the search and the filter.</summary>
    public ImmutableArray<CharacterItem> Characters { get; private set; } = [];

    // The contents of the list. The group names say what is in them.
    public CharacterGroup SignedIn { get; }

    public CharacterGroup Others { get; }

    /// <summary>Part of a character's name, or of the name of the system they are in.</summary>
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
            // A list box sets null while its items change. That is not a choice by the player.
            if (value is not null && value != field)
            {
                field = value;
                NotifySelectedChanged();
            }
        }
    }

    /// <summary>The character shown. Null for the other pages.</summary>
    public CharacterItem? SelectedCharacter
    {
        get => Selected as CharacterItem;
        set => Selected = value!;
    }

    public bool IsEveryone => Selected == Everyone;

    public bool IsSignIn => Selected == SignIn;

    /// <summary>The value to pass to <see cref="Open"/> to return to this page.</summary>
    public string SelectedId => IsEveryone ? EveryonePage : SelectedCharacter?.Name ?? SignInPage;

    public bool IsOpen { get; private set; }

    /// <param name="page">The name of a character, <see cref="SignInPage"/> or <see cref="EveryonePage"/>. Null for the page that was shown last, or the active
    /// character the first time.</param>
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
            NotifySelectedChanged(); // the box lost its selection along with its old items
        }
    }

    /// <summary>Sorts the characters that match the search and the filter into their groups. Does not request any data.</summary>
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

    private void NotifySelectedChanged()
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
