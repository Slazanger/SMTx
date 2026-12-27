using System.Diagnostics;

namespace SMTx.Eve.SignIn;

/// <summary>Where the browser goes when the player is done at EVE's page.</summary>
internal interface ISignInCallback : IDisposable
{
    string Address { get; }

    /// <summary>The code that EVE gave the browser.</summary>
    Task<string> WaitAsync(CancellationToken cancel);
}

/// <summary>
/// An address that belongs to the app itself. Phones stop an app that is behind the browser, so it cannot wait at a port there. Instead, the system opens the app with the address. Another app can
/// claim the same address, but what it gets is worth nothing without the one-time code of this one. Safe for several threads.
/// </summary>
/// <param name="address">Has to be registered for the app at developers.eveonline.com.</param>
public sealed class AppCallback(string address)
{
    /// <summary>What Android and iOS use.</summary>
    public const string UsualAddress = "eveauth-smtx://callback/";

    private volatile Waiting? _waiting;

    public string Address => address;

    /// <summary>The system opened the app with this address. Ignores everything that does not carry the secret of the sign-in that is waiting.</summary>
    public void Arrive(Uri page)
    {
        if (!page.AbsoluteUri.StartsWith(address, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (_waiting?.Take(page.Query.TrimStart('?')) != true)
        {
            // Such as when the system ended the app while the player was in the browser.
            Trace.TraceWarning("The browser came back from EVE's sign-in, but nobody waits for it any more.");
        }
    }

    internal ISignInCallback Expect(string state) => _waiting = new Waiting(this, state);

    private sealed class Waiting(AppCallback owner, string state) : ISignInCallback
    {
        private readonly TaskCompletionSource<string> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string Address => owner.Address;

        public Task<string> WaitAsync(CancellationToken cancel) => _answer.Task.WaitAsync(cancel);

        public bool Take(string query) => CallbackListener.ReadQuery(query, state) switch
        {
            ({ } code, _) => _answer.TrySetResult(code),
            (_, { } problem) => _answer.TrySetException(CallbackListener.Denied(problem)),
            _ => false,
        };

        public void Dispose() => Interlocked.CompareExchange(ref owner._waiting, null, this);
    }
}
