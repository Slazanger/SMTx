using System.Net;
using SMTx.Core.Organisations;
using SMTx.Eve.Images;
using SMTx.Eve.Web;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.Images;

public sealed class PictureSourceTests
{
    [Fact]
    public async Task Pictures_that_wait_for_each_other_are_told_together()
    {
        using var server = new SlowServer();
        using var web = new HttpMessageInvoker(server);
        var time = new ManualTime();
        using var pictures = new PictureSource(new WebSender(web, "1.2.3", time), time);
        int told = 0;
        var done = new TaskCompletionSource();
        pictures.Changed += () =>
        {
            told++;
            done.TrySetResult();
        };

        var alliances = Enumerable.Range(1, 5).Select(id => new AllianceId(id)).ToList();
        Assert.All(alliances, alliance => Assert.Null(pictures.FindLogo(alliance)));
        server.Open.SetResult();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(1, told);
        Assert.All(alliances, alliance => Assert.NotNull(pictures.FindLogo(alliance)));
    }

    /// <summary>Does not answer until it is opened.</summary>
    private sealed class SlowServer : HttpMessageHandler
    {
        public TaskCompletionSource Open { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Open.Task.WaitAsync(cancellationToken);
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) };
        }
    }
}
