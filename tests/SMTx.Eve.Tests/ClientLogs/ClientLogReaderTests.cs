using SMTx.Core.Characters;
using SMTx.Core.ClientLogs;
using SMTx.Core.Maps;
using SMTx.Eve.ClientLogs;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.ClientLogs;

public sealed class ClientLogReaderTests : IDisposable
{
    private static readonly SystemNames Names = new(ShippedMap.Load());
    private static readonly SystemId Jita = new(30000142), Perimeter = new(30000144);
    private readonly ManualTime _time = new();
    private readonly FakeLogs _logs;
    private readonly ClientLogReader _reader;

    public ClientLogReaderTests()
    {
        _logs = new FakeLogs(_time);
        _reader = new ClientLogReader(_logs.Folder, channel => channel.Contains("Intel", StringComparison.Ordinal), Names, _time);
    }

    public void Dispose()
    {
        _reader.Dispose();
        _logs.Dispose();
    }

    [Fact]
    public void What_was_there_before_is_old_and_the_rest_is_new()
    {
        using var intel = _logs.Join("Example Intel");
        intel.Say("EVE System", "Channel MOTD: be nice");
        intel.Say("Example One", "Jita +3");
        var written = _time.GetUtcNow();
        _time.Advance(300);

        var old = Assert.IsType<ChatLine>(Assert.Single(_reader.Poll().Entries));
        Assert.Equal(new ChatLine(FakeLogs.Pilot, new CharacterId(FakeLogs.PilotId), written, true, "Example Intel", "Example One", "Jita +3", written), old);

        intel.Say("Example Two", "Jita > Perimeter");
        _time.Advance(2);
        var added = Assert.IsType<ChatLine>(Assert.Single(_reader.Poll().Entries));
        Assert.Equal((false, "Jita > Perimeter", _time.GetUtcNow()), (added.IsOld, added.Text, added.Time));
        Assert.Equal((0, false), (_reader.Poll().Entries.Count, _reader.Poll().Active.Count > 0));
    }

    [Fact]
    public void Of_the_old_jumps_only_the_last_counts()
    {
        using var local = _logs.Join("Local");
        local.Arrive("Jita");
        local.Say("Example Trader", "Selling Channel changed to Local : Amarr");
        local.Arrive("Perimeter*");

        var arrived = Assert.IsType<ArrivedLine>(Assert.Single(_reader.Poll().Entries));
        Assert.Equal((Perimeter, true), (arrived.System!.Value, arrived.IsOld));

        local.Arrive("J123456");
        Assert.Equal((null, "J123456"), Assert.IsType<ArrivedLine>(Assert.Single(_reader.Poll().Entries)) is var hole ? (hole.System, hole.Name) : default);
    }

    [Fact]
    public void Local_in_another_language_is_found_by_its_ID()
    {
        using var file = new FakeLog(Path.Combine(_logs.Chat, "Lokal_20261223_175900_90000001.txt"), System.Text.Encoding.Unicode, _time);
        file.Raw("---------------\r\n  Kanal-ID:   local\r\n  Kanalname:  Lokal\r\n  Zuhörer:   Example Capsuleer\r\n  Sitzung gestartet: 2026.12.23 17:59:00\r\n---------------\r\n");
        file.Say("EVE-System", "Kanal geändert zu Lokal: Jita*");

        var arrived = Assert.IsType<ArrivedLine>(Assert.Single(_reader.Poll().Entries));
        Assert.Equal((FakeLogs.Pilot, Jita), (arrived.Listener, arrived.System!.Value));
    }

    [Fact]
    public void Game_logs_lose_their_markup_and_show_who_was_hit()
    {
        using var game = _logs.Play();
        _reader.Poll();
        game.Event("combat", "<color=0xffcc0000><b>57</b> <color=0x77ffffff><font size=10>from</font> <b><color=0xffffffff>Example Hostile</b> - Hits");
        game.Event("combat", "<color=0xff00ffff><b>12</b> to Example Hostile &amp; friends");
        game.Event("notify", "Your cloak deactivates due to proximity to a nearby Stargate.");

        var lines = _reader.Poll().Entries.Cast<GameLine>().ToList();
        Assert.Equal([("combat", "57 from Example Hostile - Hits", true), ("combat", "12 to Example Hostile & friends", false),
            ("notify", "Your cloak deactivates due to proximity to a nearby Stargate.", false)], lines.Select(line => (line.Kind, line.Text, line.Incoming)));
    }

    [Fact]
    public void A_line_waits_for_its_end()
    {
        using var intel = _logs.Join("Example Intel");
        _reader.Poll();
        intel.Raw("[ 2026.12.23 18:00:00 ] Example One > Ji");
        Assert.True(_reader.Poll() is { Active.Count: 1, Entries.Count: 0 });
        intel.Raw("ta\r\n");
        Assert.Equal("Jita", Assert.IsType<ChatLine>(Assert.Single(_reader.Poll().Entries)).Text);
    }

    [Fact]
    public void A_very_long_line_arrives_whole()
    {
        using var intel = _logs.Join("Example Intel");
        _reader.Poll();
        string text = string.Concat(Enumerable.Repeat("ジタ hostile ", 4000)).Trim();
        intel.Say("Example One", text);
        Assert.Equal(text, Assert.IsType<ChatLine>(Assert.Single(_reader.Poll().Entries)).Text);
    }

    [Fact]
    public void A_file_that_appears_later_is_new_from_its_first_line()
    {
        _reader.Poll();
        using var intel = _logs.Join("Example Intel");
        intel.Say("Example One", "Jita");
        Assert.Empty(_reader.Poll().Entries); // the folder is only listed once a second
        _time.Advance(1);
        Assert.False(Assert.Single(_reader.Poll().Entries).IsOld);
    }

    [Fact]
    public void A_client_that_writes_is_running_and_one_that_wrote_was()
    {
        using var corp = _logs.Join("Example Intel");
        _time.Advance(60);
        corp.Say("Example One", "o7");
        var then = _time.GetUtcNow();
        _time.Advance(600);
        Assert.Equal(new LogActivity(FakeLogs.Pilot, new CharacterId(FakeLogs.PilotId), then), Assert.Single(_reader.Poll().Active));
        corp.Say("Example One", "o7");
        Assert.Equal(_time.GetUtcNow(), Assert.Single(_reader.Poll().Active).Time);
    }

    [Theory]
    [InlineData("Session Started")]
    [InlineData("Sitzung gestartet")]
    public void A_game_log_from_before_a_character_is_chosen_is_left_alone(string label)
    {
        string line = new('-', 60), started = $"{_time.GetUtcNow():yyyy.MM.dd HH:mm:ss}";
        string path = Path.Combine(_logs.Game, $"{_time.GetUtcNow():yyyyMMdd_HHmmss}.txt");
        File.WriteAllText(path, $"{line}\r\n  Gamelog\r\n  {label}: {started}\r\n{line}\r\n[ {started} ] (question) Quit?\r\n");
        using var game = _logs.Play();
        for (int i = 0; i < 2; i++)
        {
            var news = _reader.Poll();
            Assert.Empty(news.Entries);
            Assert.DoesNotContain(news.Active, active => active.Listener != FakeLogs.Pilot);
            Assert.Equal(1, news.Following);
            File.AppendAllText(path, $"[ {started} ] (question) Quit?\r\n");
            _time.Advance(60);
        }
    }

    [Fact]
    public void Another_login_replaces_the_earlier_file()
    {
        using var before = _logs.Join("Local", hoursAgo: 3);
        before.Arrive("Jita");
        using var other = _logs.Join("Local", FakeLogs.Other, FakeLogs.OtherId, hoursAgo: 2);
        other.Arrive("Jita");
        using var now = _logs.Join("Local", hoursAgo: 1);
        now.Arrive("Perimeter");

        var news = _reader.Poll();
        Assert.Equal(2, news.Following);
        Assert.Equal([(FakeLogs.Pilot, Perimeter), (FakeLogs.Other, Jita)], news.Entries.Cast<ArrivedLine>().OrderBy(line => line.Id!.Value.Value).Select(line => (line.Listener, line.System!.Value)));
    }

    [Fact]
    public void Old_sessions_and_unwanted_channels_are_not_followed()
    {
        using var old = _logs.Join("Example Intel", hoursAgo: 27);
        old.Say("Example One", "Jita");
        using var corp = _logs.Join("Corp");
        corp.Say("Example One", "Jita");

        var news = _reader.Poll();
        Assert.Equal((0, 0), (news.Entries.Count, news.Following));

        _reader.Want(channel => channel == "Corp");
        Assert.True(Assert.Single(_reader.Poll().Entries).IsOld);
        _reader.Want(_ => false);
        Assert.Equal(0, _reader.Poll().Following);
    }

    [Fact]
    public void An_emptied_file_is_read_from_the_start()
    {
        using var intel = _logs.Join("Example Intel");
        intel.Say("Example One", "Jita is where this all begins, with a rather long line");
        _reader.Poll();
        intel.Empty();
        _reader.Poll();
        intel.Dispose();
        File.AppendAllText(intel.Path, "[ 2026.12.23 18:00:00 ] Example One > Perimeter\r\n", System.Text.Encoding.Unicode);
        Assert.Equal("Perimeter", Assert.IsType<ChatLine>(Assert.Single(_reader.Poll().Entries)).Text);
    }

    [Fact]
    public void One_unreadable_file_is_reported_and_the_others_are_still_read()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows locks files.");
        string locked = Path.Combine(_logs.Chat, "Example Intel_20261223_170000_90000002.txt");
        using var intel = _logs.Join("Example Intel");
        intel.Say("Example One", "Jita");
        using (new FileStream(locked, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var news = _reader.Poll();
            Assert.NotNull(news.Problem);
            Assert.Single(news.Entries);
        }

        Assert.Null(_reader.Poll().Problem);
    }

    [Fact]
    public void A_file_that_fails_for_a_while_does_not_start_again()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows locks files.");
        using var intel = _logs.Join("Example Intel");
        intel.Say("Example One", "Jita");
        intel.Say("Example One", "Perimeter");
        Assert.Equal(2, _reader.Poll().Entries.Count);
        intel.Say("Example One", "Amarr");
        using (intel.Lock())
        {
            for (int i = 0; i < 3; i++)
            {
                Assert.NotNull(_reader.Poll().Problem);
            }
        }

        Assert.Equal("Amarr", Assert.IsType<ChatLine>(Assert.Single(_reader.Poll().Entries)).Text);
    }

    [Fact]
    public void A_missing_folder_is_a_problem_until_it_is_there()
    {
        using var logs = new FakeLogs(_time, exists: false);
        using var reader = new ClientLogReader(logs.Folder, _ => true, Names, _time);
        Assert.NotNull(reader.Poll().Problem);
        logs.Create();
        _time.Advance(1);
        Assert.Null(reader.Poll().Problem);
    }

    [Fact]
    public void Channels_are_listed_with_the_last_used_first()
    {
        _logs.Join("Example_Intel", hoursAgo: 50).Dispose();
        _logs.Join("Local", hoursAgo: 2).Dispose();
        _logs.Join("Example_Intel", hoursAgo: 1).Dispose();
        File.WriteAllText(Path.Combine(_logs.Chat, "notes.txt"), "mine");

        Assert.Equal(["Example_Intel", "Local"], ClientLogReader.Channels(_logs.Folder).Select(channel => channel.Name));
        Assert.Empty(ClientLogReader.Channels(Path.Combine(_logs.Folder, "nowhere")));
    }
}
