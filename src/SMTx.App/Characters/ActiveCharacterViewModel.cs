using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;

namespace SMTx.App.Characters;

/// <summary>The active character, always in view, with the most common actions for them. It holds no data itself: it shows an item from the characters window.</summary>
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

    /// <summary>Null while there is no active character.</summary>
    public CharacterItem? Active => _characters.Active;

    public bool HasActive => Active is not null;

    /// <summary>All characters that can be active, and which one is pinned.</summary>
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

    // There is no event for the player moving the map away, or for a minute passing.
    private void OnTicked() => Active?.Look();
}
