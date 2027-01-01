using System.Net;
using System.Text.Json;
using SMTx.Core.Characters;
using SMTx.Core.Organisations;
using SMTx.Eve.Esi;
using SMTx.Eve.Web;
using SMTx.Tests.Shared;

namespace SMTx.Eve.Tests.Esi;

public sealed class OwnAffiliationsTests : IDisposable
{
    private static readonly CharacterId One = new(90000001), Two = new(90000002), Gone = new(90000003);
    private readonly FakeWeb _web = new();
    private readonly ManualTime _time = new();
    private readonly OwnAffiliations _own;

    public OwnAffiliationsTests()
    {
        _web.Put("/characters/affiliation", _ => Answer(_web.Requests[^1].Body));
        _own = new OwnAffiliations(new EsiClient(new WebSender(new HttpMessageInvoker(_web), "1.2.3", _time), _time), _time);
    }

    public void Dispose() => _own.Dispose();

    [Fact]
    public void Who_comes_in_is_asked_for_at_once_and_everybody_again_each_hour()
    {
        _own.Know([One]);
        Assert.Empty(_web.Requests);
        _own.Want(true);
        _time.Advance(1);
        Assert.Equal(new Affiliation(new(98000001), new(99000001)), _own.Poll.Value!.Characters[One]);

        _own.Know([One]);
        _time.Advance(1);
        Assert.Single(_web.Requests);
        _own.Know([One, Two]);
        _time.Advance(1);
        Assert.Equal(["[90000001]", "[90000001,90000002]"], _web.Requests.Select(request => request.Body));
        Assert.Null(_own.Poll.Value!.Characters[Two].Alliance);

        _time.Advance(3601);
        Assert.Equal(3, _web.Requests.Count);
        _own.Want(false);
        _time.Advance(7200);
        Assert.Equal(3, _web.Requests.Count);
    }

    [Fact]
    public void One_that_no_longer_exists_does_not_hide_the_others_and_is_not_asked_for_again()
    {
        _own.Know([One, Two, Gone]);
        _own.Want(true);
        _time.Advance(1);
        Assert.Equal([One, Two], _own.Poll.Value!.Characters.Keys.OrderBy(character => character.Value));
        int asked = _web.Requests.Count;
        _time.Advance(3601);
        Assert.Equal((asked + 1, "[90000001,90000002]"), (_web.Requests.Count, _web.Requests[^1].Body));
    }

    /// <summary>Like ESI, where one wrong character ID makes the whole request fail.</summary>
    private static HttpResponseMessage Answer(string body)
    {
        long[] ids = JsonSerializer.Deserialize<long[]>(body)!;
        return ids.Contains(Gone.Value) ? FakeWeb.Answer("""{"error":"Invalid character ID"}""", HttpStatusCode.BadRequest)
            : FakeWeb.Answer($"[{string.Join(',', ids.Select(id => id == One.Value ? $$"""{"character_id":{{id}},"corporation_id":98000001,"alliance_id":99000001}""" : $$"""{"character_id":{{id}},"corporation_id":98000002}"""))}]");
    }
}
