using SMTx.Core.Maps;

namespace SMTx.Core.Tests.Maps;

public sealed class SecurityStatusTests
{
    [Theory]
    [InlineData(0.945913, SecurityClass.High, "0.9")]
    [InlineData(0.45, SecurityClass.High, "0.5")]
    [InlineData(0.449, SecurityClass.Low, "0.4")]
    [InlineData(0.02, SecurityClass.Low, "0.1")]
    [InlineData(0.0, SecurityClass.Null, "0.0")]
    [InlineData(-0.02, SecurityClass.Null, "0.0")]
    [InlineData(-0.35, SecurityClass.Null, "-0.4")]
    [InlineData(-1, SecurityClass.Null, "-1.0")]
    public void Class_and_shown_value(double exact, SecurityClass expected, string shown)
    {
        var security = new SecurityStatus(exact);

        Assert.Equal(expected, security.Class);
        Assert.Equal(shown, security.ToShortText());
    }
}
