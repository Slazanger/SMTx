using System.Collections.Immutable;
using SkiaSharp;
using SMTx.App.Alerts;
using SMTx.App.Live;
using SMTx.App.Overlay;
using SMTx.App.Settings;
using SMTx.App.Travel;
using SMTx.App.World;
using SMTx.Core.Alerts;
using SMTx.Core.Maps;
using SMTx.Core.Routes;
using SMTx.Map;

namespace SMTx.App.Sharing;

/// <summary>Converts SMT's settings to this app's. Anything SMT never saved stays as it is here.</summary>
internal static class SmtImport
{
    private const string OwnScheme = "smt", TextRule = "smt-texts", FlashRule = "smt-flash";

    /// <summary>SMT's default colours. Only colours that the player changed are imported, because the classic scheme here is easier to read than SMT's own.</summary>
    private static readonly (string Smt, string Here, string Default)[] ColourNames =
    [
        ("MapBackgroundColour", "background", "#2B2B30"), ("InRegionSystemTextColour", "systemName", "#FFEBCD"), ("OutRegionSystemTextColour", "exit", "#7E8184"),
        ("NormalGateColour", "gate", "#483D8B"), ("ConstellationGateColour", "constellationGate", "#708090"), ("RegionGateColour", "regionGate", "#804040"),
        ("ConstellationHighlightColour", "constellationHighlight", "#938383"), ("IntelOverlayColour", "hostile", "#B22222"), ("IntelClearOverlayColour", "clear", "#FFA500"),
        ("CharacterTextColour", "character", "#F0BE0A"), ("FleetMemberTextColour", "fleet", "#FFFFFF"), ("ZKillDataOverlay", "kill", "#800080"),
        ("FriendlyJumpBridgeColour", "bridge", "#DAA520"), ("TheraEntranceSystem", "wormhole", "#9ACD32"), ("JumpRangeInColour", "reach", "#FFA500"), ("SelectedSystemColour", "selection", "#FFFFFF"),
    ];

    public static AppSettings WithLook(this AppSettings settings, SmtFolder smt)
    {
        var (layers, live, world, desktop, fleet, travel) = (settings.Layers, settings.Live, settings.World, settings.Desktop, settings.Fleet, settings.Travel);
        var markers = Marker(Marker(layers.Markers, SystemMarkers.JoveObservatories, "ShowJoveObservatories"), SystemMarkers.Invasion, "ShowTrigInvasions");
        return settings with
        {
            TrueSecurity = smt.Flag("ShowTrueSec") ?? settings.TrueSecurity,
            SimpleSecurity = smt.Flag("ShowSimpleSecurityView") ?? settings.SimpleSecurity,
            Layers = layers with
            {
                Markers = markers,
                CharacterNames = smt.Flag("ShowCharacterNamesOnMap") ?? layers.CharacterNames,
                OfflineCharacters = smt.Flag("ShowOfflineCharactersOnMap") ?? layers.OfflineCharacters,
                Fleet = smt.Flag("FleetShowOnMap") ?? layers.Fleet,
                Bridges = smt.Flag("ToolBox_ShowJumpBridges") ?? layers.Bridges,
                Beacons = smt.Flag("ShowCynoBeacons") ?? layers.Beacons,
            },
            Desktop = new(smt.Flag("AlwaysOnTop") ?? desktop.OnTop, smt.Flag("MinimizeToTray") ?? desktop.MinimiseToTray, smt.Flag("CloseToTray") ?? desktop.CloseToTray),
            Live = live with
            {
                FreshSeconds = Seconds("IntelFreshTime") ?? live.FreshSeconds,
                StaleSeconds = Seconds("IntelStaleTime") ?? live.StaleSeconds,
                HistoricSeconds = Seconds("IntelHistoricTime") ?? live.HistoricSeconds,
                FollowWindow = smt.Flag("SyncActiveCharacterBasedOnActiveEVEClient") ?? live.FollowWindow,
            },
            World = world with
            {
                Kills = smt.Flag("ShowZKillData") ?? world.Kills,
                KillMinutes = Whole("ZkillExpireTimeMinutes", WorldSettings.MinMinutes, WorldSettings.MaxMinutes) ?? world.KillMinutes,
            },
            Fleet = new(smt.Flag("FleetShowShipType") ?? fleet.Ships, Whole("FleetMaxMembersPerSystem", FleetSettings.MinNames, FleetSettings.MaxNames) ?? fleet.Names),
            Travel = travel with
            {
                // SMT saves whether it is off.
                AnimateRoute = !smt.Flag("DisableRoutePathAnimation") ?? travel.AnimateRoute,
                AnimateBridges = !smt.Flag("DisableJumpBridgesPathAnimation") ?? travel.AnimateBridges,
            },
        };

        int? Seconds(string name) => Whole(name, 0, LiveMapSettings.LongestSeconds);

        int? Whole(string name, int least, int most) => smt.Number(name) is { } number ? (int)Math.Clamp(number, least, most) : null;

        SystemMarkers Marker(SystemMarkers all, SystemMarkers marker, string name) => smt.Flag(name) switch
        {
            true => all | marker,
            false => all & ~marker,
            _ => all,
        };
    }

    public static AppSettings WithOverlay(this AppSettings settings, SmtFolder smt)
    {
        var overlay = settings.Overlay;
        var window = overlay.Window("");
        return settings with
        {
            Overlay = (overlay with
            {
                Background = Opacity("OverlayBackgroundOpacity") ?? overlay.Background,
                Strength = Opacity("OverlayOpacity") ?? overlay.Strength,
                Jumps = (int)Math.Clamp(smt.Number("OverlayRange") ?? overlay.Jumps, 1, OverlaySettings.MaxJumps),
                WholeRegion = smt.Flag("OverlayHunterModeShowFullRegion") ?? overlay.WholeRegion,
                NpcKills = smt.Flag("OverlayShowNPCKills") ?? overlay.NpcKills,
                NpcChange = smt.Flag("OverlayShowNPCKillDelta") ?? overlay.NpcChange,
                Strip = smt.Flag("OverlayShowRoute") ?? overlay.Strip,
            }).Checked.With("", window with { Mode = smt.Flag("OverlayGathererMode") switch { true => OverlayMode.Gatherer, false => OverlayMode.Hunter, _ => window.Mode } }),
        };

        // SMT treats 0 as not set, and shows it as 1.
        double? Opacity(string name) => smt.Number(name) is { } number ? number > 0 ? number : 1 : null;
    }

    /// <summary>SMT has a sound and a flashing window for reports, each with its own area, and texts that always trigger a sound.</summary>
    public static AppSettings WithAlerts(this AppSettings settings, SmtFolder smt)
    {
        bool sound = smt.Flag("PlayIntelSound") == true, flash = smt.Flag("FlashWindow") == true;
        AlertArea soundArea = AreaOf("PlaySoundOnlyInDangerZone"), flashArea = AreaOf("FlashWindowOnlyInDangerZone");
        bool unknown = smt.Flag("PlayIntelSoundOnUnknown") ?? true, together = soundArea == flashArea;
        var actions = (sound ? AlertActions.Sound : 0) | (flash && (together || !sound) ? AlertActions.Flash : 0);
        var rules = new List<AlertRule>
        {
            new("report", AlertTrigger.Report, IsOn: actions != 0, Actions: actions != 0 ? actions : AlertActions.Sound, Area: sound ? soundArea : flashArea, AlsoUnknown: unknown),
        };
        if (sound && flash && !together)
        {
            rules.Add(new(FlashRule, AlertTrigger.Report, Actions: AlertActions.Flash, Area: flashArea, AlsoUnknown: unknown));
        }

        if (smt.Flag("PlayIntelSoundOnAlert") == true && smt.AlertTexts is { IsEmpty: false } texts)
        {
            rules.Add(new(TextRule, AlertTrigger.Report, Texts: texts));
        }

        // Remove the rules from the last import, in case SMT has changed since.
        var alerts = settings.Alerts;
        var merged = (settings with { Alerts = alerts with { Rules = [.. alerts.ActiveRules.Where(rule => rule.Id is not (TextRule or FlashRule))], Version = AlertSettings.CurrentVersion } }).WithRules(rules);
        return smt.Number("IntelSoundVolume") is { } volume ? merged with { Alerts = merged.Alerts! with { Volume = Math.Clamp(volume, 0, 1) } } : merged;

        AlertArea AreaOf(string name) => smt.Flag(name) == true ? AlertArea.DangerZone : AlertArea.Anywhere;
    }

    /// <summary>Danger zone alerts need a zone, which SMT stores with the characters.</summary>
    public static bool NeedsZones(SmtFolder smt) =>
        (smt.Flag("PlayIntelSound") == true && smt.Flag("PlaySoundOnlyInDangerZone") == true) || (smt.Flag("FlashWindow") == true && smt.Flag("FlashWindowOnlyInDangerZone") == true);

    /// <summary>The player's own colours on top of the classic scheme. Just the classic scheme if SMT's colours were never changed.</summary>
    public static AppSettings WithColours(this AppSettings settings, SmtFolder smt)
    {
        var changed = ColourNames.Where(name => smt.Colours.TryGetValue(name.Smt, out string? colour) && colour != name.Default).ToList();
        if (changed.Count == 0)
        {
            return settings with { Scheme = "classic" };
        }

        var theme = changed.Aggregate(MapTheme.Classic, (theme, name) =>
            SKColor.TryParse(smt.Colours[name.Smt], out var colour) ? ThemeColours.All.First(one => one.Key == name.Here).With(theme, colour) : theme);
        return settings with { Scheme = OwnScheme, Schemes = [.. (settings.Schemes ?? []).Where(scheme => scheme.Id != OwnScheme), ColourSchemes.Save(OwnScheme, "SMT", theme)] };
    }

    public static AppSettings WithBridges(this AppSettings settings, SmtFolder smt, MapData map)
    {
        var travel = settings.Travel;
        return settings with { Travel = travel with { Network = smt.Bridges.Aggregate(travel.Network.Read(map), (bridges, end) => bridges.With(end)).Save() } };
    }

    public static AppSettings WithBeacons(this AppSettings settings, SmtFolder smt)
    {
        var travel = settings.Travel;
        return settings with { Travel = travel with { Beacons = [.. (travel.Beacons ?? []).Concat(smt.Beacons.Select(system => system.Value)).Distinct()] } };
    }
}
