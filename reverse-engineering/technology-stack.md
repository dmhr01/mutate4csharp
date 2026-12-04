<!-- ff-assisted -->
# Technology Stack

## Languages

| Language | Version | Usage / proportion |
|----------|---------|--------------------|
| C# | `latest` language version; targets `net8.0` | Application and tests; 141 `.cs` files total, including 42 under `tests/`. Exact percentage of all repository files is unavailable. |
| XML | N/A | Project and shared MSBuild target configuration. |
| JSON | N/A | .NET SDK selection in `global.json`. |

## Frameworks & Libraries

| Framework / library | Version | Purpose |
|---------------------|---------|---------|
| .NET | `8.0` target framework | Runtime/framework target for application and tests. |
| Microsoft.CodeAnalysis.CSharp | `4.8.0` | Roslyn C# syntax and compiler APIs; application dependency. |
| Microsoft.CodeAnalysis.NetAnalyzers | `9.0.0` | .NET code-quality analysis; private build dependency. |
| StyleCop.Analyzers | `1.2.0-beta.556` | C# style analysis; private build dependency. |
| Microsoft.CodeAnalysis.BannedApiAnalyzers | `3.3.4` | Banned API analysis; private build dependency. |

## Data Stores & Platforms

N/A — no database, queue, cache, warehouse, or object-storage dependency is declared in the inspected project manifests.

## Infrastructure & Hosting

N/A — the inspected solution defines a .NET command-line executable and test project, with no hosting or deployment platform declared.

## Build, CI/CD & Tooling

| Tool | Version | Purpose |
|------|---------|---------|
| .NET SDK | `8.0.406` (`latestFeature` roll-forward) | SDK selection, build, restore, and test command environment. |
| MSBuild / .NET SDK-style projects | SDK `8.0.406` | Builds the solution using shared targets and project manifests. |
| NuGet | N/A | Restores packages only from the configured `nuget.org` v3 source. |

## Testing Tools

| Tool | Version | Purpose |
|------|---------|---------|
| xUnit | `2.5.3` | Unit and integration test framework. |
| xunit.runner.visualstudio | `2.5.3` | Visual Studio Test Platform adapter. |
| Microsoft.NET.Test.Sdk | `17.8.0` | .NET test host and test execution integration. |
| coverlet.collector | `6.0.0` | Test coverage collection. |
| FluentAssertions | `[7.0.0,8.0.0)` | Test assertions; version range is constrained below 8.0.0. |

## Environments

| Environment | Purpose | Notes |
|-------------|---------|-------|
| N/A | No named deployment environments are configured in the inspected solution/project/SDK/NuGet files. | Execution and deployment environment details are unknown. |

## Security & Observability

- **Secrets / access**: unknown — the inspected project and package configuration do not define secret storage or access controls.
- **Monitoring / logging**: unknown — source module names include progress/reporting components, but runtime logging and monitoring behavior was not part of the inspected evidence.