<!-- ff-assisted -->
# Technology Stack

> Versions are taken from `global.json`, project manifests, and shared build targets. Counts and project structure follow `_recon.md`.

## Languages

| Language | Version | Usage / proportion |
|----------|---------|--------------------|
| C# | `latest` (`LangVersion` setting); target framework `net8.0` | Production and test source; 141 `.cs` files in the recon shallow-scan inventory. No percentage is inferred. |

## Frameworks & Libraries

| Framework / library | Version | Purpose |
|---------------------|---------|---------|
| .NET | `net8.0` target; SDK `8.0.406` requested | Runtime and build target for both projects. |
| Microsoft.CodeAnalysis.CSharp | `4.8.0` | Production dependency; manifest describes source parsing and mutation usage. |
| Microsoft.CodeAnalysis.NetAnalyzers | `9.0.0` | .NET code-quality analyzers. |
| StyleCop.Analyzers | `1.2.0-beta.556` | C# style analysis. |
| Microsoft.CodeAnalysis.BannedApiAnalyzers | `3.3.4` | Banned API analysis. |
| xUnit (`xunit`, `xunit.runner.visualstudio`) | `2.5.3` | Test framework and Visual Studio test adapter. |
| Microsoft.NET.Test.Sdk | `17.8.0` | .NET test execution infrastructure. |
| coverlet.collector | `6.0.0` | Test coverage collection. |
| FluentAssertions | `[7.0.0,8.0.0)` | Assertions in tests; version is constrained to the declared range. |
| xunit.analyzers | `1.15.0` | Test-code analyzers. |
| FluentAssertions.Analyzers | `0.34.1` | FluentAssertions usage analysis. |

## Data Stores & Platforms

| Component | Type | Purpose |
|-----------|------|---------|
| N/A | N/A | No database, queue, cache, or storage integration is declared in the inspected solution/project/build configuration. |

## Infrastructure & Hosting

| Service / platform | Purpose |
|--------------------|---------|
| N/A | No hosting or deployment platform is declared in the inspected solution/project/build configuration. The production project is configured as an executable. |

## Build, CI/CD & Tooling

| Tool | Version | Purpose |
|------|---------|---------|
| .NET SDK | `8.0.406` requested; `latestFeature` roll-forward | SDK selection via `global.json`. |
| MSBuild | Version not separately pinned | Builds the SDK-style solution and imports shared `.targets` files. |
| NuGet | Version not separately pinned | Package restore; `nuget.config` selects nuget.org and project lock files are enabled. |
| GitHub Actions | Not specified in recon | CI workflow is present at `.github/workflows/ci.yml`; workflow runtime/tool versions are not asserted here. |

## Testing Tools

| Tool | Version | Purpose |
|------|---------|---------|
| xUnit | `2.5.3` | Unit and integration test framework. |
| xunit.runner.visualstudio | `2.5.3` | Test discovery/execution adapter. |
| Microsoft.NET.Test.Sdk | `17.8.0` | Test host and SDK integration. |
| coverlet.collector | `6.0.0` | Coverage collection. |
| FluentAssertions | `[7.0.0,8.0.0)` | Test assertions. |

## Environments

| Environment | Purpose | Notes |
|-------------|---------|-------|
| Build configurations | `Debug` and `Release` solution builds | Release treats warnings as errors; Debug does not. No separate deployment environments are declared in the inspected files. |
| CI | Automated validation | A GitHub Actions workflow is identified by recon; its detailed environment configuration is outside this structure evidence. |

## Security & Observability

- **Secrets / access**: Unknown — no secrets or runtime access-management configuration is declared in the inspected solution/project/build files. Build configuration includes security analyzers and suppresses only `NU1900` for an unreachable NuGet vulnerability-audit source; the comment says other `NU1901`-`NU1904` findings still surface.
- **Monitoring / logging**: Unknown — no monitoring or logging platform is declared in the inspected structure/build files.
