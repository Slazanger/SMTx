namespace SMTx.DataGen;

/// <summary>A failure whose message is all the person running the generator needs.</summary>
internal sealed class DataGenException(string message) : Exception(message);
