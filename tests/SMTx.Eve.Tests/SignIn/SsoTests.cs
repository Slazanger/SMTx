using System.Buffers.Text;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using SMTx.Core.Characters;
using SMTx.Eve.Esi;
using SMTx.Eve.SignIn;
using SMTx.Eve.Web;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.SignIn;

public sealed class SsoTests : IDisposable
{
    private const string App = FakeSso.Client;
    private static readonly SignInPages Pages = new("Done.", "Failed.");

    private readonly ManualTime _time = new();
    private readonly FakeWeb _web = new();
    private readonly FakeSso _eve;
    private readonly SsoClient _sso;
    private readonly WebSender _sender;

    public SsoTests()
    {
        _sender = new WebSender(new HttpMessageInvoker(_web), "1.2.3", _time);
        _sso = new SsoClient(_sender, _time);
        _eve = new FakeSso(_web, _time);
    }

    public void Dispose() => _eve.Dispose();

    [Fact]
    public async Task Reads_who_signed_in_from_a_token_that_EVE_made()
    {
        _eve.Answer(_eve.Token());
        var tokens = await Refresh();

        Assert.Equal((new CharacterId(90000001), "Example Pilot", "refresh-2"), (tokens.Character, tokens.Name, tokens.RefreshToken));
        Assert.Equal([Scopes.Location, Scopes.Online], tokens.Scopes);
        Assert.Equal("grant_type=refresh_token&refresh_token=refresh-1&client_id=example-client", _web.Requests.Single(request => request.Method == "POST").Body);
        Assert.DoesNotContain("refresh-2", tokens.ToString(), StringComparison.Ordinal);

        _eve.Answer(_eve.Token(scopes: "\"esi-location.read_location.v1\"", issuer: "login.eveonline.com")); // a single scope is not a list
        Assert.Equal([Scopes.Location], (await Refresh()).Scopes);
    }

    [Fact]
    public async Task Refuses_every_token_that_is_not_right()
    {
        using var stranger = RSA.Create(2048);
        string good = _eve.Token();
        string[] parts = good.Split('.');
        string other = _eve.Token(id: 90000002);
        foreach (string bad in new[]
        {
            _eve.Token(issuer: "https://login.example.com"), _eve.Token(audience: """["another-client","EVE Online"]"""), _eve.Token(audience: $"\"{App}\""), _eve.Token(seconds: -1), _eve.Token(key: stranger),
            _eve.Token(algorithm: "none"), _eve.Token(algorithm: "HS256"), _eve.Token(keyId: "Other"), $"{other.Split('.')[0]}.{other.Split('.')[1]}.{parts[2]}", $"{parts[0]}.{parts[1]}.", "nonsense",
        })
        {
            _eve.Answer(bad);
            var error = await Assert.ThrowsAsync<SourceException>(Refresh);
            Assert.DoesNotContain(bad, error.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task A_session_renews_its_token_in_time_and_tells_what_to_save()
    {
        var saved = new List<string>();
        using var session = new EsiSession(_sso, _time, App, new(90000001), "refresh-1");
        session.Renewed += saved.Add;
        _eve.Answer(_eve.Token());
        string first = await session.TokenAsync(TestContext.Current.CancellationToken);
        _time.Advance(1200 - 61);
        Assert.Equal(first, await session.TokenAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, _web.Count("/token"));

        _time.Advance(2);
        _eve.Answer(_eve.Token(), "refresh-3");
        Assert.NotEqual(first, await session.TokenAsync(TestContext.Current.CancellationToken));
        Assert.Equal(["refresh-2", "refresh-3"], saved);
        Assert.Contains("refresh_token=refresh-2", _web.Requests[^1].Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_session_that_EVE_ended_asks_no_more_but_a_broken_connection_is_no_end()
    {
        using var session = new EsiSession(_sso, _time, App, new(90000001), "refresh-1");
        int lost = 0;
        session.Lost += () => lost++;
        _web.Put("/v2/oauth/token", "", HttpStatusCode.BadGateway);
        await Assert.ThrowsAsync<SourceException>(Ask);
        Assert.Equal((0, false), (lost, session.IsLost));

        _web.Put("/v2/oauth/token", """{"error":"invalid_grant","error_description":"Invalid refresh token refresh-1"}""", HttpStatusCode.BadRequest);
        Assert.DoesNotContain("refresh-1", (await Assert.ThrowsAsync<SourceException>(Ask)).Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<SourceException>(Ask);
        Assert.Equal((1, true, 2), (lost, session.IsLost, _web.Count("/token")));

        Task<string> Ask() => session.TokenAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_character_is_located_with_its_own_token()
    {
        _eve.Answer(_eve.Token());
        _web.Put("/characters/90000001/online", """{"online":true,"logins":5}""");
        _web.Put("/characters/90000001/location", """{"solar_system_id":30000142,"station_id":60003760}""");
        bool logs = false;
        using var feed = new CharacterFeed(new EsiClient(_sender, _time), new EsiSession(_sso, _time, App, new(90000001), "refresh-1"), _time, () => logs);
        feed.Presence.Want(true);
        feed.Location.Want(true);
        _time.Advance(1);

        Assert.Equal((true, 30000142), (feed.Presence.Value!.IsOnline, feed.Location.Value!.System.Value));
        Assert.StartsWith("Bearer ey", _web.Requests.Last(request => request.Address.EndsWith("/location", StringComparison.Ordinal)).Headers["Authorization"], StringComparison.Ordinal);

        int before = _web.Count("/location");
        _time.Advance(60);
        Assert.InRange(_web.Count("/location") - before, 11, 12);
        logs = true;
        _time.Advance(5);
        before = _web.Count("/location");
        _time.Advance(60);
        Assert.Equal(2, _web.Count("/location") - before);
        await Task.CompletedTask;
    }

    [Fact]
    public void Standings_come_from_all_pages_and_a_refused_list_does_not_hide_the_others()
    {
        _eve.Answer(_eve.Token(scopes: $"""["{Scopes.Contacts}","{Scopes.CorporationContacts}","{Scopes.AllianceContacts}"]"""));
        _web.Put("/characters/affiliation", """[{"character_id":90000001,"corporation_id":98000001,"alliance_id":99000001}]""");
        _web.Put("/characters/90000001/contacts", """[{"contact_id":99000002,"contact_type":"alliance","standing":-10}]""");
        _web.Put("/corporations/98000001/contacts", """[{"contact_id":99000003,"contact_type":"alliance","standing":5}]""", HttpStatusCode.OK, "X-Pages: 2");
        _web.Put("/corporations/98000001/contacts?page=2", """[{"contact_id":99000004,"contact_type":"alliance","standing":-5}]""", HttpStatusCode.OK, "X-Pages: 2");
        _web.Put("/alliances/99000001/contacts", """{"error":"Forbidden"}""", HttpStatusCode.Forbidden);
        using var feed = new CharacterFeed(new EsiClient(_sender, _time), new EsiSession(_sso, _time, App, new(90000001), "refresh-1"), _time, () => false);
        feed.Standings.Want(true);
        _time.Advance(1);

        Assert.Equal([10, -10, 5, -5, null], new long[] { 99000001, 99000002, 99000003, 99000004, 99000005 }.Select(id => feed.Standings.Value!.Of(new(id), null)));
    }

    [Fact]
    public async Task Signing_in_goes_through_the_browser_and_proves_who_asked()
    {
        _eve.Answer(_eve.Token());
        Uri? page = null;
        Task<string>? shown = null;
        var signIn = _sso.SignInAsync(App, [Scopes.Location, Scopes.Online], uri =>
        {
            page = uri;
            var asked = Query(uri);
            shown = VisitAsync($"/callback/?code=the-code&state={asked["state"]}"); // the listener only answers once somebody is waiting for it
            return Task.CompletedTask;
        }, Pages, TestContext.Current.CancellationToken);
        var tokens = await signIn.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        var query = Query(page!);
        Assert.StartsWith("https://login.eveonline.com/v2/oauth/authorize?", page!.ToString(), StringComparison.Ordinal);
        Assert.Equal((App, "http://localhost:8763/callback/", "S256", "code"), (query["client_id"], query["redirect_uri"], query["code_challenge_method"], query["response_type"]));
        string sent = _web.Requests.Single(request => request.Method == "POST").Body;
        string verifier = sent.Split("code_verifier=")[1];
        Assert.Equal(query["code_challenge"], Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))));
        Assert.Contains("code=the-code", sent, StringComparison.Ordinal);
        Assert.Contains("<p>Done.</p>", await shown!, StringComparison.Ordinal);
        Assert.Equal("Example Pilot", tokens.Name);
    }

    [Fact]
    public async Task On_a_phone_the_system_brings_the_answer_to_the_app()
    {
        _eve.Answer(_eve.Token());
        var callback = new AppCallback(AppCallback.DefaultAddress);
        var sso = new SsoClient(_sender, _time, app: callback);
        Uri? page = null;
        var tokens = await sso.SignInAsync(App, [Scopes.Location], uri =>
        {
            page = uri;
            callback.Arrive(new("eveauth-smtx://callback/?code=wrong&state=guessed"));
            callback.Arrive(new($"other://callback/?code=wrong&state={Query(uri)["state"]}"));
            callback.Arrive(new($"eveauth-smtx://callback/?code=the-code&state={Query(uri)["state"]}"));
            return Task.CompletedTask;
        }, Pages, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        Assert.Equal("eveauth-smtx://callback/", Query(page!)["redirect_uri"]);
        Assert.Contains("code=the-code", _web.Requests.Single(request => request.Method == "POST").Body, StringComparison.Ordinal);
        Assert.Equal("Example Pilot", tokens.Name);

        // Again, with nobody waiting: nothing happens.
        callback.Arrive(new($"eveauth-smtx://callback/?code=the-code&state={Query(page!)["state"]}"));
    }

    [Fact]
    public async Task On_a_phone_a_refusal_and_giving_up_end_the_sign_in()
    {
        var callback = new AppCallback(AppCallback.DefaultAddress);
        var sso = new SsoClient(_sender, _time, app: callback);
        var error = await Assert.ThrowsAsync<SourceException>(() => sso.SignInAsync(App, [Scopes.Location], uri =>
        {
            callback.Arrive(new($"eveauth-smtx://callback/?error=access_denied&state={Query(uri)["state"]}"));
            return Task.CompletedTask;
        }, Pages, TestContext.Current.CancellationToken));
        Assert.Equal("denied", error.Code);

        using var cancel = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sso.SignInAsync(App, [Scopes.Location], _ => cancel.CancelAsync(), Pages, cancel.Token));
    }

    [Theory]
    [InlineData("GET /callback/?code=a%2Fb&state=secret HTTP/1.1", "a/b", null)]
    [InlineData("GET /callback/?error=access_denied&state=secret HTTP/1.1", null, "access_denied")]
    [InlineData("GET /callback/?code=a&state=wrong HTTP/1.1", null, null)]
    [InlineData("GET /callback/?code=a HTTP/1.1", null, null)]
    [InlineData("POST /callback/?code=a&state=secret HTTP/1.1", null, null)]
    [InlineData("GET /favicon.ico HTTP/1.1", null, null)]
    [InlineData("", null, null)]
    public void Only_the_expected_visitor_counts(string line, string? code, string? problem) => Assert.Equal((code, problem), CallbackListener.Read(line, "secret"));

    private static Dictionary<string, string> Query(Uri page) => page.Query.TrimStart('?').Split('&').Select(pair => pair.Split('=')).ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));

    /// <summary>Acts like a browser on this computer.</summary>
    private static async Task<string> VisitAsync(string path)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, CallbackListener.Port, TestContext.Current.CancellationToken);
        await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes($"GET {path} HTTP/1.1\r\nHost: localhost\r\n\r\n"), TestContext.Current.CancellationToken);
        using var reader = new StreamReader(client.GetStream());
        return await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
    }

    private Task<SsoTokens> Refresh() => _sso.RefreshAsync(App, "refresh-1", TestContext.Current.CancellationToken);
}
