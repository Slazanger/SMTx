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

    private static ArrivedLine At(string name, int system, int minutes) => new(Pilot, null, Start.AddMinutes(minutes), false, new SystemId(system), name);
}
