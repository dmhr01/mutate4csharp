# Dependencies

## Internal Dependencies

The solution has 2 projects: the executable and its test project. The test project references the executable; application modules are namespaces within the single executable assembly, not separately versioned packages.

```mermaid
graph TD
    Cli[Cli] --> Engine[Engine]
    Engine --> Project[Project]
    Engine --> Analysis[Analysis]
    Engine --> Selection[Selection]
    Engine --> Coverage[Coverage]
    Engine --> Exec[Exec]
    Engine --> Manifest[Manifest]
    Engine --> Report[Report]
    Engine --> Model[Model]
    Analysis --> Manifest
    Analysis --> Model
    Selection --> Manifest
    Selection --> Model
    Coverage --> Exec
    Coverage --> Project
    Coverage --> Model
    Exec --> Model
    Exec --> Report
    Project --> Model
    Project --> Exec
    Manifest --> Model
    Report --> Model
    Tests[Mutate4CSharp.Tests] --> App[Mutate4CSharp executable]
```

### Cli --> Engine

- **Type**: Compile-time, same assembly.
- **Reason**: The CLI parses and validates requests, then delegates to the execution composition and orchestration.

### Engine --> Project, Analysis, Selection, Coverage, Exec, Manifest, Report, Model

- **Type**: Compile-time, same assembly.
- **Reason**: Orchestration resolves the source/test project, creates analysis and selection, obtains coverage, runs mutants, persists the manifest, and formats the result using shared value records.

### Tests --> Mutate4CSharp executable

- **Type**: Project reference (test-time).
- **Reason**: Unit and integration tests exercise the production assembly. The test project is not a runtime dependency of the CLI.

### Cross-module dependencies

- **Type**: Compile-time, same assembly.
- **Reason**: Analysis uses Manifest and Model; Selection uses Manifest and Model; Coverage uses Exec, Project, and Model; Exec uses Model and Report; Project uses Model and command execution; Manifest and Report use Model.
- **Note**: `Project.ChangedFileDetector` exposes a Git command utility through `ICommandExecutor`, but source search found no caller in the CLI execution path. It is not represented as a runtime mutation workflow dependency.

## External Dependencies

Versions below are the resolved lock-file versions where lock files record them. The license column is deliberately not inferred: project and lock manifests do not contain license metadata.

| Dependency | Version | Purpose | License |
|------------|---------|---------|---------|
| Microsoft.CodeAnalysis.CSharp | 4.8.0 | Direct application runtime dependency for C# parsing, syntax trees, semantic model, and compilation. | Not specified in manifests; verify package metadata for distribution. |
| Microsoft.CodeAnalysis.BannedApiAnalyzers | 3.3.4 | Build-time banned API analyzer; private assets. | Not specified in manifests. |
| Microsoft.CodeAnalysis.NetAnalyzers | 9.0.0 | .NET code-quality analyzers; private assets. | Not specified in manifests. |
| StyleCop.Analyzers | 1.2.0-beta.556 | C# style analysis; private assets. | Not specified in manifests. |
| coverlet.collector | 6.0.0 | Test-project coverage collector; emits Cobertura through `XPlat Code Coverage`. | Not specified in manifests. |
| Microsoft.NET.Test.Sdk | 17.8.0 | Test project build and VSTest integration. | Not specified in manifests. |
| xunit | 2.5.3 | Test framework. | Not specified in manifests. |
| xunit.runner.visualstudio | 2.5.3 | VSTest adapter for xUnit. | Not specified in manifests. |
| FluentAssertions | 7.0.0 | Test assertions; project constrains resolution to `[7.0.0,8.0.0)`. | Not specified in manifests. |
| xunit.analyzers | 1.15.0 | Test-code analyzers; private assets. | Not specified in manifests. |
| FluentAssertions.Analyzers | 0.34.1 | Test assertion analyzers; private assets. | Not specified in manifests. |
| .NET 8 BCL and runtime framework assemblies | `net8.0` | Process management, filesystem, XML, hashing, concurrency, and metadata references supplied by the installed runtime. | Runtime distribution terms; not managed as a NuGet package by this project. |
| `dotnet` CLI / MSBuild / VSTest | SDK 8.0.406 selected by `global.json` | Build and test the selected unit-test project; coverage path adds `--collect:XPlat Code Coverage`. | Toolchain distribution terms; not declared as a NuGet dependency. |

### Microsoft.CodeAnalysis.CSharp

- **Version**: 4.8.0, locked for `net8.0`.
- **Purpose**: Roslyn syntax parsing and semantic analysis used by `RoslynSourceCompiler` and mutation-site discovery. Framework references are obtained from the running runtime's trusted platform assemblies; no reference-assembly NuGet package is declared.
- **License**: Not specified in the checked-in project/lock manifests.

### Coverlet collector and test tooling

- **Version**: coverlet.collector 6.0.0; Microsoft.NET.Test.Sdk 17.8.0; xUnit and Visual Studio runner 2.5.3.
- **Purpose**: Test-time execution and coverage. The app reads generated Cobertura XML and TRX; Coverlet is not a direct application-project package.
- **License**: Not specified in the checked-in project/lock manifests.

## Runtime Data and Process Flows

- Roslyn reads the target source and produces mutation sites/scopes; the manifest service strips and may rewrite a versioned comment marker in that same file.
- Coverage mode invokes `dotnet test` for the resolved test project with the unit-only filter, TRX logger, and Coverlet collector. `CoverageRunner` reads the newest `coverage.cobertura.xml` and TRX beneath the test project's results directory.
- Mutant execution copies the repository to per-worker directories under the system temp directory, excluding build outputs, VCS metadata, test results, and the worker base. Each worker mutates a copied source span and invokes the test command against that copy.
- No database, remote API, or network service dependency is declared or used by the described CLI flow. A user-supplied `--test-command` may itself have arbitrary external dependencies; those are outside the tool's declared dependency graph.