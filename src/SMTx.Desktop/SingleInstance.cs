using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using SMTx.App;

namespace SMTx.Desktop;

/// <summary>
/// Makes sure that only one copy of the app uses a settings folder. A lock on a file there shows which copy is first, and the system releases it even
/// after a crash. Later copies contact the first one through a pipe and then exit.
/// </summary>
internal sealed partial class SingleInstance : ISingleInstance, IDisposable
{
    private const byte Come = 1, Coming = 2;
    private static readonly TimeSpan BetweenAttempts = TimeSpan.FromMilliseconds(100);

    private readonly FileStream? _lock;
    private readonly CancellationTokenSource _closing = new();
    private readonly Lock _gate = new();
    private Action? _show;
    private bool _wasCalled;

    private SingleInstance(FileStream? held, string pipe)
    {
        _lock = held;
        if (held is not null)
        {
            _ = Task.Run(() => ListenAsync(pipe, _closing.Token));
        }
    }

    /// <summary>The result of starting a copy.</summary>
    public enum Outcome
    {
        /// <summary>This copy may run.</summary>
        First,

        /// <summary>Another copy is running, and now shows its window.</summary>
        OtherResponded,

        /// <summary>Another copy is running, but does not answer.</summary>
        OtherNotResponding,
    }

    /// <param name="patience">How long to wait for a copy that is just starting, or just exiting, such as for an update.</param>
    /// <returns>The copy is null unless it is the first.</returns>
    public static (Outcome Outcome, SingleInstance? Copy) Start(string folder, TimeSpan patience)
    {
        string pipe = PipeName(folder);
        var watch = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                Directory.CreateDirectory(folder);

                // The file stays when the app exits. Deleting it could take it away from a copy that is just starting.
                return (Outcome.First, new(new FileStream(Path.Combine(folder, "running.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None), pipe));
            }
            catch (Exception error) when (error is UnauthorizedAccessException or DirectoryNotFoundException or PathTooLongException)
            {
                // Nothing can be saved there either, so two copies cannot do any harm.
                Trace.TraceWarning($"Cannot tell whether another copy is running: {error.Message}");
                return (Outcome.First, new(null, pipe));
            }
            catch (IOException) when (Call(pipe))
            {
                return (Outcome.OtherResponded, null);
            }
            catch (IOException) when (watch.Elapsed < patience)
            {
                Thread.Sleep(BetweenAttempts);
            }
            catch (IOException error)
            {
                Trace.TraceWarning($"Another copy is running, but does not answer: {error.Message}");
                return (Outcome.OtherNotResponding, null);
            }
        }
    }

    public void WhenCalled(Action show)
    {
        lock (_gate)
        {
            _show = show;
            if (!_wasCalled)
            {
                return;
            }

            _wasCalled = false;
        }

        show();
    }

    public void Dispose()
    {
        _closing.Cancel();
        _lock?.Dispose();
    }

    /// <summary>
    /// Short, because macOS only allows about 100 characters for the whole path of a pipe. Each folder has one name, however its path is written.
    /// </summary>
    internal static string PipeName(string folder)
    {
        string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (OperatingSystem.IsWindows())
        {
            path = path.ToUpperInvariant();
        }

        return $"smtx-{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..16]}";
    }

    private static bool Call(string pipe)
    {
        try
        {
            using var stream = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
            stream.Connect(200);

            // Windows only lets the program that the player just used bring a window to the front. That is this one, so it passes the right on.
            if (OperatingSystem.IsWindows() && GetNamedPipeServerProcessId(stream.SafePipeHandle.DangerousGetHandle(), out uint process))
            {
                AllowSetForegroundWindow(process);
            }

            using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            return CallAsync(stream, patience.Token).GetAwaiter().GetResult();
        }
        catch (Exception error) when (error is IOException or TimeoutException or UnauthorizedAccessException or OperationCanceledException)
        {
            return false;
        }
    }

    private static async Task<bool> CallAsync(NamedPipeClientStream stream, CancellationToken cancel)
    {
        byte[] word = [Come];
        await stream.WriteAsync(word, cancel).ConfigureAwait(false);
        return await stream.ReadAsync(word, cancel).ConfigureAwait(false) == 1 && word[0] == Coming;
    }

    private async Task ListenAsync(string pipe, CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested)
        {
            try
            {
                await using var stream = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
                await stream.WaitForConnectionAsync(cancel).ConfigureAwait(false);

                // A client that connects and says nothing must not block others.
                using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                patience.CancelAfter(TimeSpan.FromSeconds(2));
                byte[] word = new byte[1];
                if (await stream.ReadAsync(word, patience.Token).ConfigureAwait(false) == 1 && word[0] == Come)
                {
                    ShowWindow();
                    word[0] = Coming;
                    await stream.WriteAsync(word, patience.Token).ConfigureAwait(false);

                    // Wait until the other side has read the reply and disconnects.
                    _ = await stream.ReadAsync(word, patience.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Trace.TraceWarning($"Cannot listen for another copy: {error.Message}");
                await Task.Delay(TimeSpan.FromSeconds(1), cancel).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    private void ShowWindow()
    {
        Action? show;
        lock (_gate)
        {
            show = _show;
            _wasCalled = show is null; // the window is still being created
        }

        show?.Invoke();
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNamedPipeServerProcessId(nint pipe, out uint process);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(uint process);
}
