namespace SMTx.App.About;

/// <summary>The repository with the code, releases, install guide and problem reports (decision 0023).
/// The build tool uses this file too.</summary>
public static class PublicSite
{
    /// <summary>Installed copies look for updates here, so it must stay reachable for ever once there has been a release.</summary>
    public const string Repository = "Slazanger/SMTx";

    public const string Home = "https://github.com/" + Repository;

    public const string Releases = Home + "/releases";

    public const string Issues = Home + "/issues/new/choose";

    /// <summary>The invitation to SMT's Discord server.</summary>
    public const string Discord = "https://discord.gg/QSuJjNn";
}
