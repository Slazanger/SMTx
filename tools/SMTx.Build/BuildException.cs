namespace SMTx.Build;

/// <summary>A failure whose message tells the person running the build all they need to know.</summary>
internal sealed class BuildException(string message) : Exception(message);
