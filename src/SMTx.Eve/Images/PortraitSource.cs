using System.Collections.Concurrent;
using System.Net;
using SMTx.Core.Characters;
using SMTx.Eve.Web;

namespace SMTx.Eve.Images;

/// <summary>Portraits from EVE's image server, one request at a time. Keeps them until the app closes. Safe for several threads; its event comes from any.</summary>
public sealed class PortraitSource(WebSender web, TimeProvider time) : IDisposable
{
    private const int Size = 128;
    private static readonly TimeSpan Retry = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<CharacterId, byte[]> _known = [];
    private readonly ConcurrentDictionary<CharacterId, DateTimeOffset> _asked = [];
    private readonly SemaphoreSlim _one = new(1);
    private readonly CancellationTokenSource _closing = new();

    /// <summary>Another portrait is there.</summary>
    public event Action? Changed;

    /// <summary>An image file, or null while there is none. It is asked for then.</summary>
    public byte[]? Find(CharacterId character)
    {
        if (_known.TryGetValue(character, out byte[]? portrait))
        {
            return portrait;
        }

        var now = time.GetUtcNow();
        if (!_closing.IsCancellationRequested && !(now - _asked.GetValueOrDefault(character) < Retry))
        {
            _asked[character] = now;
            _ = LoadAsync(character, _closing.Token);
        }

        return _known.GetValueOrDefault(character);
    }

    public void Dispose() => _closing.Cancel();

    private async Task LoadAsync(CharacterId character, CancellationToken cancel)
    {
        try
        {
            await _one.WaitAsync(cancel).ConfigureAwait(false);
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, $"https://images.evetech.net/characters/{character}/portrait?size={Size}");
                var answer = await web.SendAsync(request, cancel).ConfigureAwait(false);
                if (answer.Status != HttpStatusCode.OK || answer.Body.Length == 0)
                {
                    throw new SourceException($"Portrait: {(int)answer.Status}", answer.Status);
                }

                _known[character] = answer.Body;
            }
            finally
            {
                _one.Release();
            }

            Changed?.Invoke();
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
        catch (SourceException error)
        {
            // A picture is only an ornament: its place stays empty, and it is tried again later.
            System.Diagnostics.Trace.TraceWarning(error.Message);
        }
    }
}
