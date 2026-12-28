using System.Diagnostics;
using System.Text.RegularExpressions;

namespace SMTx.Build;

/// <summary>The checkout being built, and the programs run in it.</summary>
internal sealed partial class Repository(string root)
{
    public string Root => root;

    public string Artifacts => Path.Combine(root, "artifacts");

    public static Repository Find()
    {
        foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            for (var folder = new DirectoryInfo(start); folder is not null; folder = folder.Parent)
            {
                if (File.Exists(Path.Combine(folder.FullName, "SMTx.slnx")))
                {
                    return new Repository(folder.FullName);
                }
            }
        }

        throw new BuildException("SMTx.slnx was not found. Run this from inside the SMTx repository.");
    }

    /// <summary>Runs dotnet, showing its output, and fails if it does.</summary>
    public void DotNet(params string[] arguments) => Run("dotnet", arguments);

    /// <summary>Runs a program, showing its output, and fails if it does.</summary>
    /// <param name="secrets">Environment variables for it. They are not shown.</param>
    public void Run(string program, string[] arguments, IReadOnlyDictionary<string, string>? secrets = null)
    {
        Console.WriteLine($"> {program} {string.Join(' ', arguments)}");
        using var process = Start(program, arguments, capture: false, secrets);
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new BuildException($"{program} {arguments[0]} returned {process.ExitCode}");
        }
    }

    /// <summary>Runs a program and returns what it wrote, without spaces and line ends around it. Fails if the program does.</summary>
    public string Read(string program, params string[] arguments)
    {
        Console.WriteLine($"> {program} {string.Join(' ', arguments)}");
        using var process = Start(program, arguments, capture: true);
        string output = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();
        return process.ExitCode == 0 ? output : throw new BuildException($"{program} {arguments[0]} returned {process.ExitCode}");
    }

    /// <summary>The same as <see cref="Run"/>, but shows only the first word of what it was told, because the rest may be a password.</summary>
    public void RunQuietly(string program, params string[] arguments)
    {
        Console.WriteLine($"> {program} {arguments[0]} ...");
        using var process = Start(program, arguments, capture: true);
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new BuildException($"{program} {arguments[0]} returned {process.ExitCode}");
        }
    }

    /// <summary>
    /// "1.2.3" when the checkout is exactly the commit tagged v1.2.3. Anything else is a development build, named
    /// after its commit and marked when it has uncommitted changes.
    /// </summary>
    public string GetVersion()
    {
        string commit = Git("rev-parse", "--short=8", "HEAD")
            ?? throw new BuildException("The version comes from git, and git could not read this checkout.");
        bool dirty = Git("status", "--porcelain") != "";

        var tags = (Git("tag", "--points-at", "HEAD", "--list", "v*") ?? "")
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(IsReleaseTag)
            .ToList();
        if (tags.Count > 1)
        {
            throw new BuildException($"This commit has more than one version tag: {string.Join(", ", tags)}");
        }

        return tags is [string release] && !dirty
            ? release[1..]
            : $"{Packages.DevelopmentVersion}.g{commit}{(dirty ? ".modified" : "")}";
    }

    /// <summary>Whether a text is the name of a tag that makes a release, such as v1.2.3 or v1.0.0-beta.1.</summary>
    public static bool IsReleaseTag(string tag) => ReleaseTag().IsMatch(tag);

    private string? Git(params string[] arguments)
    {
        try
        {
            using var process = Start("git", arguments, capture: true);
            string output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            return process.ExitCode == 0 ? output : null;
        }
        catch (BuildException)
        {
            return null; // git is not installed
        }
    }

    private Process Start(string program, string[] arguments, bool capture, IReadOnlyDictionary<string, string>? variables = null)
    {
        var start = new ProcessStartInfo(program, arguments)
        {
            WorkingDirectory = root,
            RedirectStandardOutput = capture,
        };
        foreach (var (name, value) in variables ?? new Dictionary<string, string>())
        {
            start.Environment[name] = value;
        }

        try
        {
            return Process.Start(start) ?? throw new BuildException($"{program} did not start");
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            throw new BuildException($"{program} did not start: {error.Message}");
        }
    }

    [GeneratedRegex(@"^v\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$")]
    private static partial Regex ReleaseTag();
}
