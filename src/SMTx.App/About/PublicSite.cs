namespace SMTx.App.About;

/// <summary>The public repository with the releases, the install guide and the problem reports. The code is in another one, which players cannot open (decision 0013).
/// The build tool uses this file too.</summary>
public static class PublicSite
{
    /// <summary>Installed copies look for updates here, so it must stay reachable for ever once there was a release.</summary>
    public const string Repository = "Slazanger/SMTx-releases";

    public const string Home = "https://github.com/" + Repository;

    public const string Releases = Home + "/releases";

    public const string Issues = Home + "/issues/new/choose";
}
