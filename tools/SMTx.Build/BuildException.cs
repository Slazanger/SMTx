namespace SMTx.Build;

/// <summary>A failure whose message is all the person running the build needs.</summary>
internal sealed class BuildException(string message) : Exception(message);
