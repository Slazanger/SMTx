using System.IO.Pipes;

namespace SMTx.Desktop.Tests;

public sealed class SingleInstanceTests : IDisposable
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(20);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"smtx-copy-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_second_start_calls_the_first_every_time()
    {
        var (outcome, first) = SingleInstance.Start(_folder, TimeSpan.Zero);
        using var copy = first;
        Assert.Equal(SingleInstance.Outcome.First, outcome);
        using var called = new SemaphoreSlim(0);
        first!.WhenCalled(() => called.Release());

        for (int start = 0; start < 3; start++)
        {
            Assert.Equal((SingleInstance.Outcome.OtherResponded, null), SingleInstance.Start(_folder, Soon));
            Assert.True(await called.WaitAsync(Soon, TestContext.Current.CancellationToken));
        }

        Assert.Equal(0, called.CurrentCount);
    }

    [Fact]
    public async Task A_call_before_there_is_a_window_is_not_lost()
    {
        using var first = SingleInstance.Start(_folder, TimeSpan.Zero).Copy;
        Assert.Equal(SingleInstance.Outcome.OtherResponded, SingleInstance.Start(_folder, Soon).Outcome);

        using var called = new SemaphoreSlim(0);
        first!.WhenCalled(() => called.Release());

        Assert.True(await called.WaitAsync(Soon, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void After_the_first_has_ended_the_next_one_may_run()
    {
        SingleInstance.Start(_folder, TimeSpan.Zero).Copy!.Dispose();

        var (outcome, next) = SingleInstance.Start(_folder, Soon);
        using var copy = next;

        Assert.Equal(SingleInstance.Outcome.First, outcome);
    }

    [Fact]
    public async Task A_start_while_the_first_is_ending_waits_for_it()
    {
        Directory.CreateDirectory(_folder);
        var ending = Hold();
        var start = Task.Run(() => SingleInstance.Start(_folder, Soon), TestContext.Current.CancellationToken);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.False(start.IsCompleted);

        await ending.DisposeAsync();

        var (outcome, next) = await start;
        using var copy = next;
        Assert.Equal(SingleInstance.Outcome.First, outcome);
    }

    [Fact]
    public void One_that_hangs_is_not_joined_by_a_second()
    {
        Directory.CreateDirectory(_folder);
        using var hanging = Hold();

        Assert.Equal((SingleInstance.Outcome.OtherNotResponding, null), SingleInstance.Start(_folder, TimeSpan.Zero));
    }

    [Fact]
    public async Task Somebody_who_connects_and_says_nothing_does_not_keep_others_out()
    {
        using var first = SingleInstance.Start(_folder, TimeSpan.Zero).Copy;
        await using var rude = new NamedPipeClientStream(".", SingleInstance.PipeName(_folder), PipeDirection.InOut, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
        await rude.ConnectAsync(Soon, TestContext.Current.CancellationToken);

        Assert.Equal(SingleInstance.Outcome.OtherResponded, SingleInstance.Start(_folder, Soon).Outcome);
    }

    [Fact]
    public void Other_settings_are_another_app()
    {
        using var first = SingleInstance.Start(_folder, TimeSpan.Zero).Copy;
        using var other = SingleInstance.Start(Path.Combine(_folder, "other"), TimeSpan.Zero).Copy;

        Assert.NotNull(other);
    }

    [Fact]
    public void A_folder_has_one_name_however_it_is_written()
    {
        Assert.Equal(SingleInstance.PipeName(_folder), SingleInstance.PipeName(_folder + Path.DirectorySeparatorChar));
        Assert.Equal(OperatingSystem.IsWindows(), SingleInstance.PipeName(_folder.ToUpperInvariant()) == SingleInstance.PipeName(_folder.ToLowerInvariant()));
    }

    // Holds the lock without the pipe, like a copy that has frozen or has almost exited.
    private FileStream Hold() => new(Path.Combine(_folder, "running.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
}
