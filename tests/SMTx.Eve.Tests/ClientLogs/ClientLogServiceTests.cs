using SMTx.Core.ClientLogs;
using SMTx.Core.Maps;
using SMTx.Core.Sources;
using SMTx.Eve.ClientLogs;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.ClientLogs;

public sealed class ClientLogServiceTests : IDisposable
{
    private readonly ManualTime _time = new();
    private readonly FakeLogs _logs;
    private readonly ClientLogService _service;
    private readonly List<LogEntry> _entries = [];

    public ClientLogServiceTests()
    {
        _logs = new FakeLogs(_time);
        _service = new ClientLogService(new SystemNames(ShippedMap.Load()), _time);
        _service.Arrived += news => _entries.AddRange(news.Entries);
    }

    public void Dispose()
    {
        _service.Dispose();
        _logs.Dispose();
    }

    [Fact]
    public void Tells_whether_quiet_means_quiet_or_broken()
    {
        Assert.Equal(new SourceStatus(SourceState.Off), _service.Status);

        _service.Follow(_logs.Folder, _ => true);
        _time.Advance(1);
        Assert.Equal(new SourceStatus(SourceState.Stale), _service.Status); // no client has written a log

        using var intel = _logs.Join("Example Intel");
        _time.Advance(1);
        Assert.Equal(SourceState.Live, _service.Status.State);
        _time.Advance(3700);
        Assert.Equal(SourceState.Stale, _service.Status.State);

        _service.Follow(Path.Combine(_logs.Folder, "nowhere"), _ => true);
        _time.Advance(1);
        Assert.Equal(SourceState.Unavailable, _service.Status.State);
        Assert.NotEmpty(_service.Status.Problem!);

        _service.Follow(null, _ => true);
        Assert.Equal(SourceState.Off, _service.Status.State);
    }

    [Fact]
    public void A_line_arrives_within_a_quarter_of_a_second()
    {
        using var intel = _logs.Join("Example Intel");
        _service.Follow(_logs.Folder, _ => true);
        _time.Advance(1);
        intel.Say("Example One", "Jita");
        _time.Advance(0.25);
        Assert.Equal("Jita", Assert.IsType<ChatLine>(Assert.Single(_entries)).Text);
    }
}
