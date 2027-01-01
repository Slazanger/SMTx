# 0005: One build tool, used locally and by GitHub Actions

Status: Accepted
Date: 2026-12-23

## Context

Every build must be possible both on a developer's own machine and through GitHub Actions. If the two are written separately, they drift apart, and a broken
release can only be investigated by pushing commits.

## Decision

**1. The steps live in one C# tool, `tools/SMTx.Build`.** It runs the same way on every system, with no separate PowerShell and shell scripts.

```
dotnet run --project tools/SMTx.Build -- test
dotnet run --project tools/SMTx.Build -- data
dotnet run --project tools/SMTx.Build -- package win-x64
```

**2. Workflows only call that tool.** They choose the machine, install the SDK, supply secrets and upload the results. Build logic in a workflow file is a bug.

**3. Same inputs everywhere.** `global.json` fixes the .NET SDK, `Directory.Packages.props` and lock files fix the packages, and `data/sde.lock.json` fixes
the map data.

**4. Signing is the only difference.** Without certificates, the tool makes a clearly named unsigned package. Certificates come from the environment: GitHub
secrets in Actions, the developer's own store locally. They are never in the repo.

**5. Results go to `artifacts/`,** with checksums. The version comes from the git tag, or is marked as a development build.

## What can be built where

| Package | Local machine | GitHub Actions |
|---|---|---|
| Windows | Any system | Windows |
| Linux | Any system | Linux |
| macOS | A Mac only: packaging needs Apple's tools | macOS |
| Android (phase 8) | Any system with the Android SDK and workload. Done on Windows | Linux |
| iOS (phase 8) | A Mac | macOS |
| Browser (phase 8) | Any system with the workload `wasm-tools-net10`. Done on Windows | Linux |

This assumes [Velopack](https://docs.velopack.io/packaging/cross-compiling) for desktop packages and updates. Its documentation says Windows and Linux packages
can be made on any system, but macOS ones only on a Mac. Confirm the choice at the start of phase 7. Native AOT is not used for desktop builds, because it
[cannot build for another operating system](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/cross-compile).

## Workflows

| Workflow | Runs on | Does |
|---|---|---|
| Check | Every push and pull request | Build and test on Windows, macOS and Linux |
| Package | On demand | Unsigned packages for every desktop system, to download and try |
| Release (phase 7) | A version tag | Signed packages and the website attached to a draft release, published by a person |
| Website (phase 8) | On demand | Puts the website of a published release on GitHub Pages |

Standard runners are [free for public repositories](https://docs.github.com/en/actions/reference/runners/github-hosted-runners). Pull requests from forks never
receive secrets.

## Alternatives

- **Logic in the workflow files.** Quick to start, but cannot be run locally.
- **PowerShell or shell scripts.** Fine for a few lines, but each system has one of the two that is awkward to use.
- **Nuke or Cake.** Capable, but yet another framework to learn and keep updated, for only a handful of steps.

## Consequences

- Without a Mac, macOS and iOS packages can only come from GitHub Actions.
- A package made on another system still has to be tested on the system it is for.
- The tool and the Check and Package workflows are part of phase 0, so every later phase can be tried on all three systems.
