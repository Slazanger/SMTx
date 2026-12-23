using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Panels;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Characters;

namespace SMTx.App.Characters;

/// <summary>One of the player's characters.</summary>
public sealed partial class CharacterItem(Character character, LiveData live, MapWorkspace maps, Navigation navigation, SettingsService settings) : ObservableObject
{
    private Character _now = character;

    public string Name => _now.Name;

    /// <summary>Where they are, and whether their client runs.</summary>
    public string Place => $"{PlaceName} · {(_now.IsOnline ? Strings.Online : Strings.Offline)}";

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

    private void Change(CharacterSettings changed)
    {
        if (changed != Settings)
        {
            settings.Change(s => s with { Characters = new Dictionary<string, CharacterSettings>(s.Characters ?? new Dictionary<string, CharacterSettings>()) { [Name] = changed } });
            OnPropertyChanged(string.Empty);
        }
    }
}

/// <summary>Every character whose client was seen, with the danger zone of each.</summary>
public sealed partial class CharactersViewModel : PanelViewModel
{
    private readonly LiveData _live;
    private readonly Func<Character, CharacterItem> _make;

    public CharactersViewModel(string id, LiveData live, MapWorkspace maps, Navigation navigation, SettingsService settings)
        : base(id)
    {
        _live = live;
        _make = character => new CharacterItem(character, live, maps, navigation, settings);
        live.CharactersChanged += Refresh;
        OnDispose(() => live.CharactersChanged -= Refresh);
        Refresh();
    }

    public static PanelInfo Info(LiveData live, MapWorkspace maps, Navigation navigation, SettingsService settings) => new(
        "characters", () => Strings.PanelCharacters, Icons.Characters, id => new CharactersViewModel(id, live, maps, navigation, settings), Capabilities.ClientLogs);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial ImmutableArray<CharacterItem> Items { get; private set; } = [];

    public bool IsEmpty => Items.IsEmpty;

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
    }
}
