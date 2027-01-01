using System.Diagnostics;

namespace SMTx.Eve.SignIn;

/// <summary>Where the browser goes when the player has finished on EVE's page.</summary>
internal interface ISignInCallback : IDisposable
{
    string Address { get; }

    /// <summary>The code that EVE gave to the browser.</summary>
    Task<string> WaitAsync(CancellationToken cancel);
}

/// <summary>
/// An address that belongs to the app itself, or a page next to it on the web. Phones suspend an app that is behind the browser, so it cannot listen on a port
/// there. Instead, the system opens the app with the address. Another app can claim the same address, but what it receives is worthless without this app's
/// one-time code. Thread-safe.
/// </summary>
/// <param name="address">Must be registered for the app at developers.eveonline.com.</param>
#pragma warning disable CA1001 // Whoever waits for the answer disposes of it.
public sealed class AppCallback(string address)
#pragma warning restore CA1001
{
    /// <summary>The address used on Android and iOS.</summary>
    public const string DefaultAddress = "eveauth-smtx://callback/";

    private volatile Waiting? _waiting;

    public string Address => address;

    /// <summary>The system opened the app with this address. Ignores any address that does not carry the secret of the pending sign-in.</summary>
    /// <returns>Whether EVE let the player in and the app can take it from here.</returns>
    public bool Arrive(Uri page)
    {
        if (!page.AbsoluteUri.StartsWith(address, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        bool isAwaited = false, isGood = false;
        if (_waiting is { } waiting)
        {
            (isAwaited, isGood) = waiting.Take(page.Query.TrimStart('?'));
        }

        if (!isAwaited)
        {
            // For example, when the system closed the app while the player was in the browser.
            Trace.TraceWarning("The browser came back from EVE's sign-in, but nobody waits for it any more.");
        }

        return isGood;
    }

    internal ISignInCallback Expect(string state) => _waiting = new Waiting(this, state);

    private sealed class Waiting(AppCallback owner, string state) : ISignInCallback
    {
        private readonly TaskCompletionSource<string> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string Address => owner.Address;

        public Task<string> WaitAsync(CancellationToken cancel) => _answer.Task.WaitAsync(cancel);

        public (bool IsAwaited, bool IsGood) Take(string query) => CallbackListener.ReadQuery(query, state) switch
        {
            ({ } code, _) when _answer.TrySetResult(code) => (true, true),
            (null, { } problem) => (_answer.TrySetException(CallbackListener.Denied(problem)), false),
            _ => (false, false),
        };

        public void Dispose() => Interlocked.CompareExchange(ref owner._waiting, null, this);
    }
}
