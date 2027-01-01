using System.Net;
using SMTx.Core.Characters;
using SMTx.Eve.SignIn;
using SMTx.Eve.Web;

namespace SMTx.Eve.Esi;

/// <summary>One signed-in character. Gets a new access token when the old one expires. Thread-safe; its events can be raised on any thread.</summary>
public sealed class EsiSession(SsoClient sso, TimeProvider time, string clientId, CharacterId character, string refreshToken) : IDisposable
{
    private static readonly TimeSpan Early = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _one = new(1);
    private string _refreshToken = refreshToken;
    private SsoTokens? _tokens;

    /// <summary>EVE issued a new refresh token, which has to be saved.</summary>
    public event Action<string>? Renewed;

    /// <summary>EVE no longer accepts the sign-in. The player has to sign in again.</summary>
    public event Action? Lost;

    public CharacterId Character => character;

    public bool IsLost { get; private set; }

    /// <summary>The permissions that the player granted. Null until the first token has arrived.</summary>
    public IReadOnlyCollection<string>? Allowed => _tokens?.Scopes;

    public static EsiSession Start(SsoClient sso, TimeProvider time, string clientId, SsoTokens tokens) => new(sso, time, clientId, tokens.Character, tokens.RefreshToken) { _tokens = tokens };

    /// <summary>An access token that is valid for at least another minute.</summary>
    internal async Task<string> TokenAsync(CancellationToken cancel)
    {
        await _one.WaitAsync(cancel).ConfigureAwait(false);
        bool renewed = false;
        try
        {
            if (IsLost)
            {
                throw new SourceException("EVE sign-in: this character has to sign in again.", HttpStatusCode.Unauthorized);
            }

            if (_tokens is null || _tokens.Expires - time.GetUtcNow() < Early)
            {
                // Must not be cancelled halfway: the answer may contain the only refresh token that still works.
                var tokens = await sso.RefreshAsync(clientId, _refreshToken, CancellationToken.None).ConfigureAwait(false);
                if (tokens.Character != character)
                {
                    throw new SourceException("EVE sign-in: the token is for another character.");
                }

                renewed = tokens.RefreshToken != _refreshToken;
                (_tokens, _refreshToken) = (tokens, tokens.RefreshToken);
            }

            return _tokens.AccessToken;
        }
        catch (SourceException error) when (error.Code == "invalid_grant")
        {
            IsLost = true;
            Lost?.Invoke();
            throw;
        }
        finally
        {
            _one.Release();
            if (renewed)
            {
                Renewed?.Invoke(_refreshToken);
            }
        }
    }

    /// <summary>ESI rejected the token, so the next request gets a new one.</summary>
    internal void DiscardTokens() => _tokens = null;

    /// <summary>Signs out: EVE revokes this app's access to the character.</summary>
    public Task RevokeAsync(CancellationToken cancel) => sso.RevokeAsync(clientId, _refreshToken, cancel);

    public void Dispose() => _one.Dispose();
}
