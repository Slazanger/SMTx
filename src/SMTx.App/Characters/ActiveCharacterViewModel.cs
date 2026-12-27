using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;

namespace SMTx.App.Characters;

/// <summary>Who is active, always in view, with what is done most often for them. It knows nothing itself: it shows an item of the window of the characters.</summary>
public sealed partial class ActiveCharacterViewModel : ObservableObject, IDisposable
{
    private readonly CharacterList _characters;
    private readonly LiveData _live;
    private readonly Navigation _navigation;

    public ActiveCharacterViewModel(CharacterList characters, CharacterSwitchViewModel switcher, LiveData live, Navigation navigation)
    {
        (_characters, _live, _navigation, Switch) = (characters, live, navigation, switcher);
        characters.Changed += Refresh;
        live.Ticked += OnTicked;
    }

    /// <summary>Null while there is nobody.</summary>
    public CharacterItem? Active => _characters.Active;

    public bool HasActive => Active is not null;

    /// <summary>Everybody who can be active, and who stays it.</summary>
    public CharacterSwitchViewModel Switch { get; }

    public void Dispose()
    {
        _characters.Changed -= Refresh;
        _live.Ticked -= OnTicked;
    }

    [RelayCommand]
    private void Manage() => _navigation.ShowCharacters(Active?.Name);

    private void Refresh()
    {
        OnPropertyChanged(nameof(Active));
        OnPropertyChanged(nameof(HasActive));
    }

    // Nobody tells when the player moves the map away, or when a minute has passed.
    private void OnTicked() => Active?.Look();
}
