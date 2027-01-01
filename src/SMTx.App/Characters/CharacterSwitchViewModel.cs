using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Characters;

namespace SMTx.App.Characters;

/// <summary>A character that can be made active.</summary>
public sealed partial class CharacterChoice(Character character, LiveData live, MapWorkspace maps) : ObservableObject
{
    private Character _now = character;

    public string Name => _now.Name;

    public string Place => _now.PlaceIn(maps);

    public bool IsActive => live.Active == Name;

    public bool IsPinned => live.Pinned == Name;

    public bool HasWarning => live.HasWarning(Name);

    public void Update(Character character)
    {
        _now = character;
        OnPropertyChanged(string.Empty);
    }

    /// <summary>The text read by a screen reader.</summary>
    public override string ToString() => Name;

    [RelayCommand]
    private void Pick() => live.Activate(Name);
}

/// <summary>Shows the active character in the main window, and lets the player change or pin them.</summary>
public sealed partial class CharacterSwitchViewModel : ObservableObject, IDisposable
{
    private readonly LiveData _live;
    private readonly MapWorkspace _maps;
    private readonly SettingsService _settings;
    private readonly Navigation _navigation;

    public CharacterSwitchViewModel(LiveData live, MapWorkspace maps, SettingsService settings, Navigation navigation)
    {
        (_live, _maps, _settings, _navigation) = (live, maps, settings, navigation);
        live.CharactersChanged += Refresh;
        settings.Changed += OnSettingsChanged;
        Refresh();
    }

    public ImmutableArray<CharacterChoice> Choices { get; private set; } = [];

    /// <summary>The active character. Null while there is none.</summary>
    public CharacterChoice? Selected
    {
        get => Choices.FirstOrDefault(choice => choice.IsActive);
        set
        {
            // A box sets null while its items change. That is not a choice by the player.
            if (value is { IsActive: false })
            {
                value.PickCommand.Execute(null);
            }
        }
    }

    /// <summary>Whether there is a character to show.</summary>
    public bool HasActive => _live.ActiveCharacter is not null;

    /// <summary>Whether there are characters to choose from, even if none of them is in the game.</summary>
    public bool HasChoices => !Choices.IsEmpty;

    /// <summary>Whether there is more than one character, so that it matters which one a command is for.</summary>
    public bool HasSeveral => Choices.Length > 1;

    public string? Name => _live.ActiveCharacter?.Name;

    public string? Place => _live.ActiveCharacter?.PlaceIn(_maps);

    public string Hint => !HasChoices ? Strings.NoCharacters : !HasActive ? Strings.SwitchHint : $"{Strings.ActiveCharacter}: {Name} · {Place}\n{(IsPinned ? Strings.Format(Strings.PinnedHint, _live.Pinned) : Strings.SwitchHint)}";

    /// <summary>Whether the character shown is the pinned one.</summary>
    public bool IsPinned => _live.Pinned is { } pinned && pinned == _live.Active;

    /// <summary>Describes <see cref="HasPin"/>. Names the pinned character even if they have not been seen yet.</summary>
    public string PinText => Strings.Format(Strings.PinCharacter, _live.Pinned ?? Name);

    public bool HasPin
    {
        get => _live.Pinned is not null;
        set
        {
            if (value != HasPin)
            {
                _live.Pin(value ? _live.Active : null);
            }
        }
    }

    public void Dispose()
    {
        _live.CharactersChanged -= Refresh;
        _settings.Changed -= OnSettingsChanged;
    }

    /// <summary>Opens the active character's page.</summary>
    [RelayCommand]
    private void Manage() => _navigation.ShowCharacters(Name);

    private void OnSettingsChanged(AppSettings before)
    {
        if (before.Live != _settings.Current.Live)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        // The items are reused, so that the keyboard does not lose its place in an open list.
        var characters = _live.Characters;
        if (!Choices.Select(choice => choice.Name).SequenceEqual(characters.Select(character => character.Name)))
        {
            Choices = [.. characters.Select(character => Choices.FirstOrDefault(choice => choice.Name == character.Name) ?? new CharacterChoice(character, _live, _maps))];
        }

        foreach (var (choice, character) in Choices.Zip(characters))
        {
            choice.Update(character);
        }

        OnPropertyChanged(string.Empty);
        OnPropertyChanged(nameof(Selected)); // the box lost its selection along with its old items
    }
}

internal static class CharacterText
{
    /// <summary>A character's location, and whether their client is running.</summary>
    public static string PlaceIn(this Character character, MapWorkspace maps) =>
        $"{character.SystemIn(maps)} · {(character.IsOnline ? Strings.Online : Strings.Offline)}";

    /// <summary>Only a character's location.</summary>
    public static string SystemIn(this Character character, MapWorkspace maps) => character.System is { } system ? maps.Data[system].Name.In(maps.Language) : character.Place ?? Strings.PlaceUnknown;
}
