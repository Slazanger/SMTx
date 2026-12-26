using System.Collections.Immutable;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Panels;
using SMTx.App.Resources;

namespace SMTx.App.Characters;

/// <summary>Where every character is, at a glance. What belongs to them is in the window of the characters.</summary>
public sealed partial class CharactersViewModel : PanelViewModel
{
    public const string PanelId = "characters";

    private readonly CharacterList _list;
    private readonly Navigation _navigation;

    public CharactersViewModel(string id, CharacterList list, Navigation navigation)
        : base(id)
    {
        (_list, _navigation) = (list, navigation);
        list.Changed += OnChanged;
        OnDispose(() => list.Changed -= OnChanged);
    }

    public static PanelInfo Info(CharacterList list, Navigation navigation) => new(
        PanelId, () => Strings.PanelCharacters, Icons.Characters, id => new CharactersViewModel(id, list, navigation));

    public ImmutableArray<CharacterItem> Items => _list.Items;

    public bool IsEmpty => Items.IsEmpty;

    [RelayCommand]
    private void Manage() => _navigation.ShowCharacters();

    private void OnChanged() => OnPropertyChanged(string.Empty);
}
