using System.Text.RegularExpressions;
using SMTx.App.Characters;
using SMTx.App.Maps;
using SMTx.App.Settings;
using SMTx.App.World;
using SMTx.Core.Characters;
using SMTx.Map;
using SMTx.Eve.SignIn;
using SMTx.Tests.Shared;

namespace SMTx.App.Tests.World;

/// <summary>The plan's own test for live data: a long session with several characters stays within ESI's limits.</summary>
public sealed partial class LongSessionTests(ITestOutputHelper output)
{
    private const int Characters = 5, Hours = 2;

    [Fact]
    public void Two_hours_with_five_characters_stay_far_inside_the_limits()
    {
        TestApp? app = null;
        var web = FakeNewEden.Make();
        using var eve = new FakeSso(web, new Clock(() => app!.Time));
        web.Expires = address => LifeOf(address) is { } seconds ? app!.Time.GetUtcNow().AddSeconds(seconds) : null;
        var saved = Enumerable.Range(1, Characters).Select(i => new SavedSignIn(90000000 + i, $"Example {i}", FakeSso.Client)).ToArray();
        foreach (var character in saved)
        {
            web.Put($"/characters/{character.Id}/online", """{"online":true}""");

            // Always on the move, which is the worst case.
            web.Put($"/characters/{character.Id}/location", _ => FakeWeb.Answer($$"""{"solar_system_id":{{(app!.Time.GetUtcNow().Minute % 2 == 0 ? FakeNewEden.Jita : FakeNewEden.Perimeter).Value}}}"""));
        }

        eve.Allowed = $"""["{FakeSso.Location}","{FakeSso.Online}","{string.Join("\",\"", Scopes.Standings)}"]""";
        web.Put("/contacts", "[]");
        web.Put("/characters/affiliation", """[{"character_id":90000001,"corporation_id":98000001,"alliance_id":99000001}]""");
        var times = new List<(DateTimeOffset Time, string Address)>();
        eve.Know([.. saved.Select(character => ($"r{character.Id}", character.Id, character.Name))]);
        app = new TestApp(new AppSettings { SignIn = new SignInSettings(FakeSso.Client, true, saved) }, web: web, tokens: new Store());
        ShowEverything(app);

        for (int second = 0; second < Hours * 3600; second++)
        {
            int before = web.Requests.Count;
            app.Time.Advance(1);
            times.AddRange(web.Requests.Skip(before).Select(request => (app.Time.GetUtcNow(), request.Address)));
        }

        var esi = times.Where(request => request.Address.Contains("esi.evetech.net", StringComparison.Ordinal)).ToList();
        foreach (var route in esi.GroupBy(request => Numbers().Replace(request.Address, "{}")).OrderByDescending(route => route.Count()))
        {
            output.WriteLine($"{route.Count(),6} {route.Key}");
        }

        output.WriteLine($"{times.Count - esi.Count,6} others: {string.Join(", ", times.Where(request => !request.Address.Contains("esi.evetech.net", StringComparison.Ordinal)).GroupBy(request => new Uri(request.Address).Host).Select(host => $"{host.Key} {host.Count()}"))}");

        // Location and online status share a bucket for each character: 1200 tokens in 15 minutes, at 2 per answer.
        int most = saved.Max(character => Most(esi.Where(request => request.Address.Contains($"/characters/{character.Id}/", StringComparison.Ordinal)).Select(request => request.Time)));
        int all = Most(esi.Select(request => request.Time));
        output.WriteLine($"Most in 15 minutes: {most} for one character ({most * 2} tokens of 1200), {all} together");
        Assert.InRange(most * 2, 1, 600);
        Assert.InRange(all, 1, 1500);
        Assert.InRange(times.Count(request => request.Address.EndsWith("/oauth/token", StringComparison.Ordinal)), Characters, Characters * Hours * 4);
        Assert.All(app.Live.Characters, character => Assert.True(character.IsOnline));
        Assert.Equal(Core.Sources.SourceState.Live, app.SignIn.Status.State);
    }

    /// <summary>How long the real server's answers are valid, in seconds. Taken from the server in December 2026.</summary>
    private static double? LifeOf(string address) =>
        !address.Contains("esi.evetech.net", StringComparison.Ordinal) ? null
        : address.Contains("/system_", StringComparison.Ordinal) || address.EndsWith("/affiliation", StringComparison.Ordinal) ? 3600
        : address.EndsWith("/fw/systems", StringComparison.Ordinal) ? 1800
        : address.EndsWith("/incursions", StringComparison.Ordinal) || address.EndsWith("/sovereignty/systems", StringComparison.Ordinal) ? 300
        : address.EndsWith("/online", StringComparison.Ordinal) ? 60
        : address.EndsWith("/status", StringComparison.Ordinal) ? 30
        : 5;

    private static int Most(IEnumerable<DateTimeOffset> times)
    {
        var all = times.Order().ToList();
        int most = 0, from = 0;
        for (int to = 0; to < all.Count; to++)
        {
            while (all[to] - all[from] >= TimeSpan.FromMinutes(15))
            {
                from++;
            }

            most = Math.Max(most, to - from + 1);
        }

        return most;
    }

    private static void ShowEverything(TestApp app)
    {
        var map = app.Panel<MapViewModel>("map");
        map.Appear(true);
        map.Value = map.ValueChoices.Single(choice => choice.Value == ValueKind.Travel);
        map.Background = map.BackgroundChoices.Single(choice => choice.Value == BackgroundKind.Standings);
        foreach (string panel in new[] { "details", "kills", "camps", "sovereignty", "conflicts" })
        {
            app.Shell.Panels.Find(panel)!.Content.Appear(true);
        }
    }

    [GeneratedRegex("[0-9]+")]
    private static partial Regex Numbers();

    /// <summary>The clock of an app that is created later.</summary>
    private sealed class Clock(Func<TimeProvider> time) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => time().GetUtcNow();
    }

    private sealed class Store : ITokenStore
    {
        public Task<string?> LoadAsync(CharacterId character, CancellationToken cancel) => Task.FromResult<string?>($"r{character}");

        public Task SaveAsync(CharacterId character, string token, CancellationToken cancel) => Task.CompletedTask;

        public Task DeleteAsync(CharacterId character, CancellationToken cancel) => Task.CompletedTask;
    }
}
