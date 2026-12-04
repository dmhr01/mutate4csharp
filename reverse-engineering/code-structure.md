<!-- ff-assisted -->
# Code Structure

## Build System

- **Type**: .NET SDK-style solution using MSBuild.
- **Config files**: `mutate4csharp.sln`, `src/Mutate4CSharp/Mutate4CSharp.csproj`, `tests/Mutate4CSharp.Tests/Mutate4CSharp.Tests.csproj`, `Mutate4CSharp.Common.targets`, `Mutate4CSharp.Tests.Common.targets`, `global.json`, `nuget.config`.
- The solution contains **2 projects**: one executable application and one test project. Both target `net8.0`.
- `global.json` selects SDK `8.0.406` and permits `latestFeature` roll-forward. Shared targets enable nullable reference types, implicit usings, latest C# language version, XML documentation, analyzers, and lock-file restore.
- NuGet sources are cleared and restricted to `nuget.org`.

## Directory Layout

> Direct-file counts below are reused from `_recon.md`; generated `bin`, `obj`, `TestResults`, `.vs`, and `.git` content is excluded from the inventory.

| Directory | Purpose | Approx. files |
|-----------|---------|---------------|
| `.github/` | Repository agent, skill, and CI configuration | 2 |
| `.github/agents/` | Agent definitions | 4 |
| `.github/skills/` | Repository-specific skills | 3 |
| `.github/workflows/` | CI workflow configuration | 1 |
| `docs/` | Project decisions and design documentation | 2 |
| `docs/features/` | Feature-level requirements and plans | 2 |
| `src/Mutate4CSharp/` | Executable project, entry point, and shared source files | 6 |
| `src/Mutate4CSharp/Analysis/` | Roslyn source analysis and mutation-site construction | 9 |
| `src/Mutate4CSharp/Cli/` | Command-line parsing, validation, and user-facing orchestration | 15 |
| `src/Mutate4CSharp/Coverage/` | Coverage parsing, running, and cleanup | 5 |
| `src/Mutate4CSharp/Engine/` | Isolated mutation execution and worker/workspace coordination | 8 |
| `src/Mutate4CSharp/Exec/` | Run planning, execution coordination, and outcomes | 18 |
| `src/Mutate4CSharp/Manifest/` | Manifest parsing, serialization, hashing, and persistence | 8 |
| `src/Mutate4CSharp/Model/` | Mutation, coverage, run, and result data types | 14 |
| `src/Mutate4CSharp/Project/` | Project layout, source discovery, and module resolution | 5 |
| `src/Mutate4CSharp/Report/` | Progress reporting and formatted reports | 5 |
| `src/Mutate4CSharp/Selection/` | Changed-scope, line, and coverage-based selection | 8 |
| `tests/Mutate4CSharp.Tests/` | Unit and integration test project | 38 |
| `tests/Mutate4CSharp.Tests/Exec/` | Execution-related tests | 1 |
| `tests/Mutate4CSharp.Tests/Integration/` | Integration tests | 5 |

## File Inventory

- `mutate4csharp.sln` - Groups the application and test projects under `src` and `tests` solution folders.
- `src/Mutate4CSharp/Program.cs` - Application entry point.
- `src/Mutate4CSharp/Mutate4CSharp.csproj` - .NET 8 executable project and Roslyn dependency declaration.
- `tests/Mutate4CSharp.Tests/Mutate4CSharp.Tests.csproj` - .NET 8 test project and application project reference.
- `Mutate4CSharp.Common.targets` - Shared compiler, analyzer, nullable, warnings, and package-lock settings.
- `Mutate4CSharp.Tests.Common.targets` - Shared test settings and test/analyzer dependencies.
- `global.json` - SDK selection and roll-forward policy.
- `nuget.config` - NuGet package-source allowlist.

## File Types

| Extension / type | Count | Role |
|------------------|-------|------|
| `.cs` | 141 | C# source and test files across the repository. |
| `.cs` under `tests/` | 42 | Test C# files; subset of the repository-wide C# count. |
| Other extensions | ~ | Present in project, build, configuration, and documentation files; not counted in recon. |

## Design Patterns

### Concern-Based Modules

- **Location**: `src/Mutate4CSharp/Analysis/`, `Cli/`, `Coverage/`, `Engine/`, `Exec/`, `Manifest/`, `Model/`, `Project/`, `Report/`, and `Selection/`.
- **Purpose**: Separates the application's analysis, command-line, execution, persistence, selection, and reporting responsibilities into 10 immediate source modules.

### Interface-Based Boundaries

- **Location**: `Coverage/ICoverageRunner.cs`; `Exec/` and `Engine/` declarations such as `ICommandExecutor`, `IMutationWorker`, `IWorkerPool`, and `IWorkspaceManager`.
- **Purpose**: Provides named contracts around execution, worker, workspace, and coverage responsibilities; implementation details are not inferred from filenames alone.

## Critical Dependencies

### Microsoft.CodeAnalysis.CSharp

- **Version**: `4.8.0`.
- **Usage**: Declared by the application project; provides Roslyn C# compiler APIs for source analysis and mutation.

### Test Packages

- **Version**: `xunit` `2.5.3`, `xunit.runner.visualstudio` `2.5.3`, `Microsoft.NET.Test.Sdk` `17.8.0`, `coverlet.collector` `6.0.0`, and `FluentAssertions` `[7.0.0,8.0.0)`.
- **Usage**: Declared in shared test targets for test execution, assertions, and coverage collection.