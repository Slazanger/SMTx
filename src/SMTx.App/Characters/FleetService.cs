using System.Collections.Immutable;
using SMTx.App.Live;
using SMTx.App.Maps;
using SMTx.App.Resources;
using SMTx.App.Settings;
using SMTx.Core.Characters;
using SMTx.Core.Ships;
using SMTx.Map;

namespace SMTx.App.Characters;

/// <summary>Shows the fleet's members on the maps. It outlives the shell. Use it on the UI thread.</summary>
public sealed class FleetService : IDisposable
{
    private readonly MapWorkspace _maps;
    private readonly LiveData _live;
    private readonly WorldData _world;
    private readonly LiveSituation _situation;
    private readonly SignInService _signIn;
    private readonly SettingsService _settings;

    public FleetService(MapWorkspace maps, LiveData live, WorldData world, LiveSituation situation, SignInService signIn, SettingsService settings)
    {
        (_maps, _live, _world, _situation, _signIn, _settings) = (maps, live, world, situation, signIn, settings);
        signIn.Changed += Refresh;
        live.CharactersChanged += Refresh;
        world.Changed += OnWorldChanged;
        settings.Changed += OnSettingsChanged;
        Refresh();
    }

    /// <summary>Raised when the members, their names or the appearance of their marks change.</summary>
    public event Action? Changed;

    /// <summary>Null while nothing is known.</summary>
    public Fleet? Fleet => _signIn.Fleet;

    public FleetSettings Look => _settings.Current.Fleet;

    public string NameOf(FleetMember member) => _world.NameOf(member.Id.Value) ?? Strings.UnknownName;

    public string ShipOf(FleetMember member) => _world.Ships.Find(member.Ship)?.Name.In(_maps.Language) ?? "";

    public void Dispose()
    {
        _signIn.Changed -= Refresh;
        _live.CharactersChanged -= Refresh;
        _world.Changed -= OnWorldChanged;
        _settings.Changed -= OnSettingsChanged;
    }

    private void OnWorldChanged(WorldParts parts)
    {
        if (parts.HasFlag(WorldParts.Names) && Fleet is { Members.IsEmpty: false })
        {
            Refresh();
        }
    }

    private void OnSettingsChanged(AppSettings before)
    {
        if (before.Fleet != _settings.Current.Fleet || before.Layers.Fleet != _settings.Current.Layers.Fleet)
        {
            _signIn.Look();
            Refresh();
        }
    }

    private void Refresh()
    {
        // The player's own characters already have their own marks.
        var own = _live.Characters.Select(character => character.Id).OfType<CharacterId>().ToHashSet();
        ImmutableArray<FleetMark> marks = !_settings.Current.Layers.Fleet ? [] :
        [
            .. (Fleet?.Members ?? []).Where(member => !own.Contains(member.Id) && _maps.Data.Find(member.System) is not null).GroupBy(member => member.System).OrderBy(system => system.Key.Value).Select(system =>
            {
                var members = system.ToList();
                string all = Strings.Format(Strings.FleetHere, members.Count);
                return new FleetMark(system.Key, all, members.Count > Math.Clamp(Look.Names, FleetSettings.MinNames, FleetSettings.MaxNames) ? all : string.Join('\n', members.Select(TextOf).Order(StringComparer.CurrentCulture)));
            }),
        ];
        _situation.Fleet = _situation.Fleet.SequenceEqual(marks) ? _situation.Fleet : marks;
        Changed?.Invoke();
    }

    private string TextOf(FleetMember member) => Look.Ships && ShipOf(member) is { Length: > 0 } ship ? $"{NameOf(member)} ({ship})" : NameOf(member);
}
