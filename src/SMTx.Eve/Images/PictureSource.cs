using System.Collections.Concurrent;
using System.Net;
using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Eve.Web;

namespace SMTx.Eve.Images;

/// <summary>
/// Portraits, logos and icons from EVE's image server, requested one at a time and kept until the app closes. Thread-safe; its event can come from any thread.
/// </summary>
public sealed class PictureSource(WebSender web, TimeProvider time) : IDisposable
{
    private const int PortraitSize = 128, LogoSize = 64, IconSize = 64, BetweenNews = 10;
    private static readonly TimeSpan Retry = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, byte[]> _known = [];
    private readonly ConcurrentDictionary<string, DateTimeOffset> _asked = [];
    private readonly SemaphoreSlim _one = new(1);
    private readonly CancellationTokenSource _closing = new();
    private int _waiting, _untold;

    /// <summary>More pictures are available.</summary>
    public event Action? Changed;

    /// <summary>An image file, or null if it is not available yet, in which case it is requested.</summary>
    public byte[]? Find(CharacterId character) => Find($"characters/{character}/portrait?size={PortraitSize}");

    public byte[]? FindLogo(AllianceId alliance) => Find($"alliances/{alliance}/logo?size={LogoSize}");

    /// <summary>The server keeps faction logos among the corporation logos.</summary>
    public byte[]? FindLogo(FactionId faction) => Find($"corporations/{faction}/logo?size={LogoSize}");

    public byte[]? FindIcon(ImplantId implant) => Find($"types/{implant.Value}/icon?size={IconSize}");

    public void Dispose() => _closing.Cancel();

    /// <param name="address">The path to request from the server, which also identifies the picture here.</param>
    private byte[]? Find(string address)
    {
        if (_known.TryGetValue(address, out byte[]? picture))
        {
            return picture;
        }

        var now = time.GetUtcNow();
        if (!_closing.IsCancellationRequested && !(now - _asked.GetValueOrDefault(address) < Retry))
        {
            _asked[address] = now;
            Interlocked.Increment(ref _waiting);
            _ = LoadAsync(address, _closing.Token);
        }

        return _known.GetValueOrDefault(address);
    }

    private async Task LoadAsync(string address, CancellationToken cancel)
    {
        try
        {
            await _one.WaitAsync(cancel).ConfigureAwait(false);
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, $"https://images.evetech.net/{address}");
                var answer = await web.SendAsync(request, cancel).ConfigureAwait(false);
                if (answer.Status != HttpStatusCode.OK || answer.Body.Length == 0)
                {
                    throw new SourceException($"Picture: {(int)answer.Status}", answer.Status);
                }

                _known[address] = answer.Body;
                Interlocked.Exchange(ref _untold, 1);
            }
            finally
            {
                _one.Release();
            }

        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
        catch (SourceException error)
        {
            // Pictures are only decoration: the space stays empty, and the picture is requested again later.
            System.Diagnostics.Trace.TraceWarning(error.Message);
        }

        // With owners on the map there are many pictures, so raise the event now and then, not for each one.
        if (Interlocked.Decrement(ref _waiting) % BetweenNews == 0 && !cancel.IsCancellationRequested && Interlocked.Exchange(ref _untold, 0) == 1)
        {
            Changed?.Invoke();
        }
    }
}
