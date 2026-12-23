using System.Globalization;

namespace SMTx.Core.Organisations;

public readonly record struct AllianceId(long Value)
{
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}

public readonly record struct CorporationId(long Value)
{
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
