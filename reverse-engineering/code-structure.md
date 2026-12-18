<!-- ff-assisted -->
# Code Structure

## Build System

- **Type**: .NET SDK-style solution using MSBuild and NuGet.
- **Config files**: `mutate4csharp.sln`, `global.json`, `nuget.config`, `Mutate4CSharp.Common.targets`, `Mutate4CSharp.Tests.Common.targets`, `src/Mutate4CSharp/Mutate4CSharp.csproj`, `tests/Mutate4CSharp.Tests/Mutate4CSharp.Tests.csproj`, and project `packages.lock.json` files.
- The solution contains one executable production project and one test project. The test project references the production project.
- `global.json` requests SDK `8.0.406` and permits the latest feature-band roll-forward.
- Shared targets enable nullable reference types, implicit usings, latest C# language version, XML documentation, analyzers, and locked package restore. Release treats warnings as errors; Debug does not.
- `nuget.config` clears other package sources and configures nuget.org.

## Directory Layout

> Exact counts are reused from `_recon.md`. Top-level rows are recursive file totals; nested rows are direct-file counts. Generated `bin/` and `obj/` content is excluded from logical counts.

| Directory | Purpose | Approx. files |
|-----------|---------|---------------|
| `.github/` | Agent guidance, skills, and workflow configuration | 10 (recursive) |
| `.github/agents/` | Agent guidance | 4 (direct) |
| `.github/skills/` | Build/test and retrospective guidance | 3 (direct) |
| `.github/workflows/` | CI workflow | 1 (direct) |
| `docs/` | Project decisions and meta-design | 4 (recursive) |
| `docs/features/` | Port plan and task template | 2 (direct) |
| `src/` | Production project tree | 101 (recursive) |
| `src/Mutate4CSharp/` | Project manifest, lock file, entry point, and top-level contracts | 6 (direct) |
| `src/Mutate4CSharp/Analysis/` | Production source module | 9 (direct) |
| `src/Mutate4CSharp/Cli/` | Production source module | 15 (direct) |
| `src/Mutate4CSharp/Coverage/` | Production source module | 5 (direct) |
| `src/Mutate4CSharp/Engine/` | Production source module | 8 (direct) |
| `src/Mutate4CSharp/Exec/` | Production source module | 18 (direct) |
| `src/Mutate4CSharp/Manifest/` | Production source module | 8 (direct) |
| `src/Mutate4CSharp/Model/` | Production source module | 14 (direct) |
| `src/Mutate4CSharp/Project/` | Production source module | 5 (direct) |
| `src/Mutate4CSharp/Report/` | Production source module | 5 (direct) |
| `src/Mutate4CSharp/Selection/` | Production source module | 8 (direct) |
| `tests/` | Test project tree | 44 (recursive) |
| `tests/Mutate4CSharp.Tests/` | Test sources and test project files; includes nested test directories | 38 (direct) |
| `tests/Mutate4CSharp.Tests/Exec/` | Execution-related test directory | 1 (direct) |
| `tests/Mutate4CSharp.Tests/Integration/` | Integration tests | 5 (direct) |

## File Inventory

- `mutate4csharp.sln` - Groups the production and test projects into Debug and Release solution configurations.
- `src/Mutate4CSharp/Mutate4CSharp.csproj` - Defines the .NET 8 executable and its Roslyn package reference.
- `tests/Mutate4CSharp.Tests/Mutate4CSharp.Tests.csproj` - Defines the test project and references the production project.
- `global.json` - Selects the .NET SDK version and roll-forward policy.
- `Mutate4CSharp.Common.targets` - Shares compiler, analyzer, warning, documentation, and restore settings.
- `Mutate4CSharp.Tests.Common.targets` - Shares test-project package and test configuration.
- `nuget.config` - Restricts package restore to nuget.org.
- `src/Mutate4CSharp/packages.lock.json` and `tests/Mutate4CSharp.Tests/packages.lock.json` - Lock restored package graphs.
- `src/Mutate4CSharp/Program.cs` - Production entry point.
- `src/Mutate4CSharp/CliArguments.cs`, `CliMode.cs`, and `ITestCommandExecutor.cs` - Top-level CLI and execution contracts identified by recon.

## File Types

> Repository shallow-scan extension counts from `_recon.md`.

| Extension / type | Count | Role |
|------------------|-------|------|
| `.cs` | 141 | C# production and test source |
| `.csproj` | 2 | .NET project manifests |
| `.sln` | 1 | Visual Studio solution |
| `.targets` | 2 | Shared MSBuild configuration |
| `.yml` | 2 | Workflow/automation configuration |
| `.json` | 1 | JSON configuration in the shallow inventory |
| `.md` | 14 | Documentation and project guidance |
| `.config` | 1 | NuGet package-source configuration |

## Design Patterns

### Concern-based source organization

- **Location**: `src/Mutate4CSharp/` immediate subdirectories.
- **Purpose**: Separates production source into ten named modules: `Analysis`, `Cli`, `Coverage`, `Engine`, `Exec`, `Manifest`, `Model`, `Project`, `Report`, and `Selection`. Responsibilities beyond the directory names are not inferred here.

### Shared MSBuild configuration

- **Location**: `Mutate4CSharp.Common.targets` and `Mutate4CSharp.Tests.Common.targets`.
- **Purpose**: Centralizes compiler/analyzer settings and test dependencies for the solution projects.

### Locked package restore

- **Location**: Both project lock files and shared targets.
- **Purpose**: Uses NuGet lock files to keep dependency resolution reproducible.

### Project-referenced tests

- **Location**: `tests/Mutate4CSharp.Tests/Mutate4CSharp.Tests.csproj`.
- **Purpose**: The test project references the production project directly.

## Critical Dependencies

### Microsoft.CodeAnalysis.CSharp

- **Version**: `4.8.0`.
- **Usage**: Declared by the production project; the project manifest identifies it as the runtime dependency for source parsing and mutation.

### .NET SDK and target framework

- **Version**: SDK `8.0.406` requested; target framework `net8.0`.
- **Usage**: Builds and runs the executable and test projects.

### xUnit and test tooling

- **Version**: `xunit` `2.5.3`, `xunit.runner.visualstudio` `2.5.3`, `Microsoft.NET.Test.Sdk` `17.8.0`, and `coverlet.collector` `6.0.0`.
- **Usage**: Test execution and coverage collection in the test project.
