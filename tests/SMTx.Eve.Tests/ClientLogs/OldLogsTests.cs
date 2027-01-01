using SMTx.Eve.ClientLogs;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.ClientLogs;

public sealed class OldLogsTests : IDisposable
{
    private readonly ManualTime _time = new();
    private readonly FakeLogs _logs;

    public OldLogsTests() => _logs = new(_time);

    [Fact]
    public void Only_old_logs_are_found_and_deleted()
    {
        string oldChat = Make(_logs.Join("Local", hoursAgo: 24 * 40), 40), oldGame = Make(_logs.Play(hoursAgo: 24 * 40), 40);
        string recent = Make(_logs.Join("Local", hoursAgo: 24 * 3), 3), stillUsed = Make(_logs.Join("Example Intel", hoursAgo: 24 * 40), 0);
        string notes = Own(Path.Combine(_logs.Chat, "my notes.txt")), other = Own(Path.Combine(_logs.Folder, "Local_20200101_120000_1.txt"));

        var found = OldLogs.Find(_logs.Folder, TimeSpan.FromDays(30), _time.GetUtcNow());
        Assert.Equal([oldChat, oldGame], found.Files.Order());
        Assert.Equal(new FileInfo(oldChat).Length + new FileInfo(oldGame).Length, found.Bytes);
        Assert.True(File.Exists(oldChat)); // finding files does not delete any

        Assert.Equal((2, null), found.Delete(CancellationToken.None));
        Assert.False(File.Exists(oldChat) || File.Exists(oldGame));
        Assert.All([recent, stillUsed, notes, other], file => Assert.True(File.Exists(file)));
        Assert.Empty(OldLogs.Find(_logs.Folder, TimeSpan.FromDays(30), _time.GetUtcNow()).Files);
    }

    [Fact]
    public void A_log_of_today_is_never_old()
    {
        Make(_logs.Join("Local", hoursAgo: 20), 0.8);
        Assert.Empty(OldLogs.Find(_logs.Folder, TimeSpan.Zero, _time.GetUtcNow()).Files);
    }

    [Fact]
    public void A_file_that_was_written_to_after_all_is_kept()
    {
        string file = Make(_logs.Join("Local", hoursAgo: 24 * 40), 40);
        var found = OldLogs.Find(_logs.Folder, TimeSpan.FromDays(30), _time.GetUtcNow());
        File.SetLastWriteTimeUtc(file, _time.GetUtcNow().UtcDateTime);
        Assert.Equal((0, null), found.Delete(CancellationToken.None));
        Assert.True(File.Exists(file));
    }

    public void Dispose() => _logs.Dispose();

    private string Own(string path)
    {
        File.WriteAllText(path, "mine");
        File.SetLastWriteTimeUtc(path, _time.GetUtcNow().AddDays(-400).UtcDateTime);
        return path;
    }

    private string Make(FakeLog log, double daysAgo)
    {
        log.Dispose();
        File.SetLastWriteTimeUtc(log.Path, _time.GetUtcNow().AddDays(-daysAgo).UtcDateTime);
        return log.Path;
    }
}
