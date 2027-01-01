namespace SMTx.DataGen;

/// <summary>A failure whose message tells the person running the generator all they need to know.</summary>
internal sealed class DataGenException(string message) : Exception(message);
