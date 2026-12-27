using System.Net;
using System.Net.Sockets;
using System.Text;
using SMTx.Eve.Web;

namespace SMTx.Eve.SignIn;

/// <summary>What the player reads in the browser after signing in, in the language of the app.</summary>
public sealed record SignInPages(string Done, string Failed);

/// <summary>
/// Waits on this computer for the browser to come back from EVE's sign-in page. Only programs on this computer can reach it, and it ignores everything that does
/// not carry the secret it was made with.
/// </summary>
internal sealed class CallbackListener : ISignInCallback
{
    /// <summary>The callback that has to be registered for the app at developers.eveonline.com.</summary>
    public const int Port = 8763;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private readonly string _state;
    private readonly SignInPages _pages;
    private readonly List<TcpListener> _listeners = [];

    /// <param name="port">Zero for any that is free, which only tests can use.</param>
    public CallbackListener(string state, SignInPages pages, int port = Port)
    {
        (_state, _pages) = (state, pages);

        // "localhost" can mean either of them, depending on the browser.
        foreach (var address in new[] { IPAddress.Loopback, IPAddress.IPv6Loopback })
        {
            var listener = new TcpListener(address, port);
            try
            {
                listener.Start();
                _listeners.Add(listener);
                port = ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            catch (SocketException error)
            {
                listener.Dispose();
                if (address.AddressFamily == AddressFamily.InterNetwork)
                {
                    throw new SourceException($"Cannot wait for the sign-in at port {port}: {error.Message}", inner: error);
                }

                // Some computers have no IPv6.
                System.Diagnostics.Trace.TraceInformation($"No sign-in over IPv6: {error.Message}");
            }
        }

        Address = $"http://localhost:{port}/callback/";
    }

    public string Address { get; }

    /// <summary>The code that EVE gave the browser.</summary>
    public async Task<string> WaitAsync(CancellationToken cancel)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var answer = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var stopping = stop.Token.Register(() => answer.TrySetCanceled(stop.Token));
        var listening = _listeners.Select(listener => ListenAsync(listener, answer, stop.Token)).ToArray();
        try
        {
            return await answer.Task.ConfigureAwait(false);
        }
        finally
        {
            await stop.CancelAsync().ConfigureAwait(false);
            await Task.WhenAll(listening).ConfigureAwait(false);
        }
    }

    public void Dispose() => _listeners.ForEach(listener => listener.Dispose());

    /// <summary>Reads the first line of a request.</summary>
    /// <returns>The code, the problem, or nothing if the request is not the one that is waited for.</returns>
    internal static (string? Code, string? Problem) Read(string line, string state)
    {
        string[] words = line.Split(' ');
        if (words.Length < 2 || words[0] != "GET" || !words[1].StartsWith("/callback", StringComparison.Ordinal) || !words[1].Contains('?', StringComparison.Ordinal))
        {
            return default;
        }

        return ReadQuery(words[1][(words[1].IndexOf('?', StringComparison.Ordinal) + 1)..], state);
    }

    /// <summary>Reads what stands behind the question mark of the address.</summary>
    internal static (string? Code, string? Problem) ReadQuery(string query, string state)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string pair in query.Split('&'))
        {
            string[] sides = pair.Split('=', 2);
            values[sides[0]] = sides.Length > 1 ? Uri.UnescapeDataString(sides[1].Replace('+', ' ')) : "";
        }

        return values.GetValueOrDefault("state") != state ? default
            : values.TryGetValue("error", out string? error) ? (null, values.GetValueOrDefault("error_description", error))
            : values.TryGetValue("code", out string? code) && code.Length > 0 ? (code, null)
            : default;
    }

    internal static SourceException Denied(string problem) => new($"EVE sign-in: {problem}") { Code = "denied" };

    private async Task ListenAsync(TcpListener listener, TaskCompletionSource<string> answer, CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested)
        {
            try
            {
                using var client = await listener.AcceptTcpClientAsync(cancel).ConfigureAwait(false);
                using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                patience.CancelAfter(Patience);
                await AnswerAsync(client.GetStream(), answer, patience.Token).ConfigureAwait(false);
            }
            catch (Exception error) when (error is OperationCanceledException or IOException or SocketException)
            {
                // One bad or slow visitor must not end the wait for the right one.
                System.Diagnostics.Trace.TraceInformation($"A visit to the sign-in address ended early: {error.Message}");
            }
        }
    }

    private async Task AnswerAsync(NetworkStream stream, TaskCompletionSource<string> answer, CancellationToken cancel)
    {
        byte[] buffer = new byte[16 * 1024];
        int length = 0;
        while (length < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(length), cancel).ConfigureAwait(false);
            length += read;
            if (read == 0 || buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8) >= 0)
            {
                break;
            }
        }

        string line = Encoding.ASCII.GetString(buffer, 0, length).Split("\r\n")[0];
        var (code, problem) = Read(line, _state);
        string text = code is not null ? _pages.Done : problem is not null ? _pages.Failed : "";
        byte[] page = Encoding.UTF8.GetBytes(
            $"<!DOCTYPE html><meta charset=\"utf-8\"><title>SMTx</title><body style=\"font:18px sans-serif;margin:15vh auto;max-width:32em;text-align:center\"><p>{WebUtility.HtmlEncode(text)}</p>");
        string head = $"HTTP/1.1 {(text.Length > 0 ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {page.Length}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n";
        try
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head), cancel).ConfigureAwait(false);
            await stream.WriteAsync(page, cancel).ConfigureAwait(false);
        }
        finally
        {
            // The code counts even if the browser did not wait for the page.
            if (code is not null)
            {
                answer.TrySetResult(code);
            }
            else if (problem is not null)
            {
                answer.TrySetException(Denied(problem));
            }
        }
    }
}
