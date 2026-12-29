using System.Collections.Concurrent;
using System.Net;
using SMTx.Core.Characters;
using SMTx.Core.Maps;
using SMTx.Core.Organisations;
using SMTx.Eve.Web;

namespace SMTx.Eve.Images;

/// <summary>Portraits, logos and icons from EVE's image server, one request at a time. Keeps them until the app closes. Safe for several threads; its event comes from any.</summary>
public sealed class PictureSource(WebSender web, TimeProvider time) : IDisposable
{
    private const int PortraitSize = 128, LogoSize = 64, IconSize = 64, BetweenNews = 10;
    private static readonly TimeSpan Retry = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, byte[]> _known = [];
    private readonly ConcurrentDictionary<string, DateTimeOffset> _asked = [];
    private readonly SemaphoreSlim _one = new(1);
    private readonly CancellationTokenSource _closing = new();
    private int _waiting, _untold;

    /// <summary>More pictures are there.</summary>
    public event Action? Changed;

    /// <summary>An image file, or null while there is none. It is asked for then.</summary>
    public byte[]? Find(CharacterId character) => Find($"characters/{character}/portrait?size={PortraitSize}");

    public byte[]? FindLogo(AllianceId alliance) => Find($"alliances/{alliance}/logo?size={LogoSize}");

    /// <summary>The server has the logos of factions between those of corporations.</summary>
    public byte[]? FindLogo(FactionId faction) => Find($"corporations/{faction}/logo?size={LogoSize}");

    public byte[]? FindIcon(ImplantId implant) => Find($"types/{implant.Value}/icon?size={IconSize}");

    public void Dispose() => _closing.Cancel();

    /// <param name="address">What to ask the server for, which also names the picture here.</param>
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
            // A picture is only an ornament: its place stays empty, and it is tried again later.
            System.Diagnostics.Trace.TraceWarning(error.Message);
        }

        // With owners on the map there are many. Tell now and then, not for each.
        if (Interlocked.Decrement(ref _waiting) % BetweenNews == 0 && !cancel.IsCancellationRequested && Interlocked.Exchange(ref _untold, 0) == 1)
        {
            Changed?.Invoke();
        }
    }
}
