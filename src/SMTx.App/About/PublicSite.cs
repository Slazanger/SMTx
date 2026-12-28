namespace SMTx.App.About;

/// <summary>The repository with the code, the releases, the install guide and the problem reports (decision 0023).
/// The build tool uses this file too.</summary>
public static class PublicSite
{
    /// <summary>Installed copies look for updates here, so it must stay reachable for ever once there was a release.</summary>
    public const string Repository = "Slazanger/SMTx";

    public const string Home = "https://github.com/" + Repository;

    public const string Releases = Home + "/releases";

    public const string Issues = Home + "/issues/new/choose";
}
