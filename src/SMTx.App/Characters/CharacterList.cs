using System.Collections.Immutable;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Overlay;
using SMTx.App.Settings;
using SMTx.App.Travel;

namespace SMTx.App.Characters;

/// <summary>Every character whose client was seen or that signed in, for the window. Each item stays the same one while the character is there.</summary>
public sealed class CharacterList : IDisposable
{
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly Situation _situation;
    private readonly SignInService _signIn;
    private readonly OverlayService? _overlays;
    private readonly SettingsService _settings;
    private readonly Func<Core.Characters.Character, CharacterItem> _make;

    public CharacterList(LiveData live, WorldData world, Situation situation, SignInService signIn, TravelService travel, OverlayService? overlays, MapWorkspace maps, Navigation navigation, SettingsService settings, SystemActions actions)
    {
        (_live, _world, _situation, _signIn, _overlays, _settings) = (live, world, situation, signIn, overlays, settings);
        var choices = new CharacterChoices();
        _make = character => new CharacterItem(character, live, world, situation, signIn, travel, overlays, maps, navigation, settings, actions, choices);
        live.CharactersChanged += Refresh;
        signIn.Changed += Refresh;
        situation.StandingsChanged += Refresh;
        world.Changed += OnWorldChanged;
        settings.Changed += OnSettingsChanged;
        if (overlays is not null)
        {
            overlays.Changed += Refresh;
        }

        Refresh();
    }

    /// <summary>Somebody came or went, or something about them changed.</summary>
    public event Action? Changed;

    public ImmutableArray<CharacterItem> Items { get; private set; } = [];

    public CharacterItem? Active => Items.FirstOrDefault(item => item.IsActive);

    public void Dispose()
    {
        _live.CharactersChanged -= Refresh;
        _signIn.Changed -= Refresh;
        _situation.StandingsChanged -= Refresh;
        _world.Changed -= OnWorldChanged;
        _settings.Changed -= OnSettingsChanged;
        if (_overlays is not null)
        {
            _overlays.Changed -= Refresh;
        }
    }

    private void OnSettingsChanged(AppSettings before)
    {
        // Other panels give them a ship or options too, and what everybody shares is shown for those without.
        var now = _settings.Current;
        if (before.Characters != now.Characters || before.Travel != now.Travel || before.Live != now.Live)
        {
            Refresh();
        }
    }

    private void OnWorldChanged(WorldParts parts)
    {
        // Portraits come with the names.
        if ((parts & (WorldParts.Names | WorldParts.Affiliations)) != 0)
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

        Changed?.Invoke();
    }
}
