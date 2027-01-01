using SMTx.Core.Characters;
using SMTx.Core.ClientLogs;
using SMTx.Core.Maps;

namespace SMTx.Core.Tests.Characters;

public sealed class CharacterTrackerTests
{
    private const string Pilot = "Example Capsuleer", Other = "Second Example";
    private static readonly DateTimeOffset Start = new(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);
    private readonly CharacterTracker _tracker = new();

    [Fact]
    public void Knows_where_a_character_went()
    {
        Assert.True(_tracker.Arrived(At("Jita", 30000142, 0)));
        Assert.False(_tracker.Arrived(At("Jita", 30000142, 5)));
        Assert.True(_tracker.Arrived(At("Perimeter", 30000144, 10)));
        Assert.False(_tracker.Arrived(At("Jita", 30000142, 2))); // an older line that was read late
        Assert.Equal((new SystemId(30000144), "Perimeter"), (_tracker.Find(Pilot)!.System!.Value, _tracker.Find(Pilot)!.Place));

        Assert.True(_tracker.Arrived(new ArrivedLine(Pilot, null, Start.AddMinutes(20), false, null, "J123456")));
        Assert.Equal((null, "J123456"), (_tracker.Find(Pilot)!.System, _tracker.Find(Pilot)!.Place));
    }

    [Fact]
    public void Without_windows_the_logs_tell_who_is_online()
    {
        _tracker.Seen(Pilot, new(1), Start);
        _tracker.Refresh(Start.AddMinutes(59), null);
        Assert.True(_tracker.Find(Pilot)!.IsOnline);
        _tracker.Refresh(Start.AddMinutes(61), null);
        Assert.False(_tracker.Find(Pilot)!.IsOnline);
    }

    [Fact]
    public void With_windows_a_closed_client_is_soon_offline()
    {
        _tracker.Seen(Pilot, new(1), Start);
        _tracker.Seen(Other, new(2), Start);
        _tracker.Refresh(Start.AddMinutes(3), new HashSet<string> { Pilot });
        Assert.True(_tracker.Find(Pilot)!.IsOnline);
        Assert.False(_tracker.Find(Other)!.IsOnline);
    }

    [Fact]
    public void Nothing_new_keeps_the_same_list()
    {
        _tracker.Seen(Pilot, null, Start);
        _tracker.Seen("", null, Start);
        _tracker.Refresh(Start, null);
        var before = _tracker.All;
        _tracker.Refresh(Start.AddSeconds(1), null);
        Assert.True(before == _tracker.All);
        Assert.Single(before);
    }

    [Fact]
    public void The_logs_are_faster_than_ESI_but_ESI_wins_when_it_knows_something_newer()
    {
        SystemId jita = new(30000142), perimeter = new(30000144);
        _tracker.Arrived(At("Perimeter", 30000144, 10));
        _tracker.SignedIn(Pilot, new(1), true);
        Assert.Equal((new CharacterId(1), true), (_tracker.Find(Pilot)!.Id!.Value, _tracker.Find(Pilot)!.IsSignedIn));

        Assert.False(_tracker.Located(new(1), jita, "Jita", Start.AddMinutes(9))); // from before the jump
        Assert.False(_tracker.Located(new(1), jita, "Jita", Start.AddMinutes(10).AddSeconds(5))); // ESI lags
        Assert.Equal(perimeter, _tracker.Find(Pilot)!.System);

        Assert.True(_tracker.Located(new(1), jita, "Jita", Start.AddMinutes(15))); // playing on another computer
        Assert.True(_tracker.Arrived(At("Perimeter", 30000144, 16)));

        Assert.True(_tracker.Located(new(1), null, null, Start.AddMinutes(20)));
        _tracker.Located(new(1), null, "J123456", Start.AddMinutes(20)); // the name arrives later
        Assert.Equal((null, "J123456"), (_tracker.Find(Pilot)!.System, _tracker.Find(Pilot)!.Place));
    }

    [Fact]
    public void ESI_tells_who_is_online_on_another_computer()
    {
        _tracker.SignedIn(Pilot, new(1), true);
        _tracker.Refresh(Start, null);
        Assert.False(_tracker.Find(Pilot)!.IsOnline);

        _tracker.Present(new(1), true, Start);
        _tracker.Refresh(Start.AddMinutes(1), new HashSet<string>());
        Assert.True(_tracker.Find(Pilot)!.IsOnline);
        _tracker.Refresh(Start.AddMinutes(4), new HashSet<string>()); // ESI has been silent since then
        Assert.False(_tracker.Find(Pilot)!.IsOnline);

        // When the open windows are not known, ESI is more reliable than a quiet log.
        _tracker.Seen(Pilot, new(1), Start);
        _tracker.Present(new(1), false, Start.AddMinutes(5));
        _tracker.Refresh(Start.AddMinutes(5), null);
        Assert.False(_tracker.Find(Pilot)!.IsOnline);
    }

    [Fact]
    public void Signing_out_leaves_only_what_the_logs_know()
    {
        _tracker.Seen(Pilot, new(1), Start);
        _tracker.SignedIn(Pilot, new(1), true);
        _tracker.SignedIn(Other, new(2), true);
        Assert.Equal(2, _tracker.All.Length);

        _tracker.SignedIn(Pilot, new(1), false);
        _tracker.SignedIn(Other, new(2), false);
        Assert.Equal([Pilot], _tracker.All.Select(character => character.Name));
        Assert.False(_tracker.All[0].IsSignedIn);
    }

    private static ArrivedLine At(string name, int system, int minutes) => new(Pilot, null, Start.AddMinutes(minutes), false, new SystemId(system), name);
}
