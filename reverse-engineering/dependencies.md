# Dependencies

## Internal Dependencies

```mermaid
graph TD
  CLI[Cli] --> Engine[Engine]
  CLI --> Coverage[Coverage]
  CLI --> Exec[Exec]
  CLI --> Project[Project]
  CLI --> Report[Report]
  Engine --> Analysis[Analysis]
  Engine --> Coverage
  Engine --> Exec
  Engine --> Manifest[Manifest]
  Engine --> Model[Model]
  Engine --> Project
  Engine --> Report
  Engine --> Selection[Selection]
  Analysis --> Manifest
  Analysis --> Model
  Coverage --> Exec
  Coverage --> Model
  Coverage --> Project
  Exec --> Model
  Exec --> Report
  Exec --> CLI
  Manifest --> Model
  Project --> Model
  Report --> Model
  Selection --> Coverage
  Selection --> Manifest
  Selection --> Model
  Tests[Mutate4CSharp.Tests] --> CLI
  Tests --> Production[Mutate4CSharp production project]
```

### CLI --> Engine

- **Type**: Compile/runtime.
- **Reason**: `CliApplication` parses requests and delegates runnable commands to `CliExecution`, created through `CliExecutionFactory`.

### Engine --> Analysis, Project, Coverage, Selection, Exec, Manifest, Report, Model

- **Type**: Compile/runtime.
- **Reason**: The engine assembles the invocation context, resolves the target and test project, creates baseline coverage, selects sites, runs mutants, writes clean manifests, formats results, and returns exit codes.

### Coverage --> Exec, Project, Model

- **Type**: Compile/runtime.
- **Reason**: Coverage runs a command through `ICommandExecutor` for a resolved `ModuleResolution`, then returns baseline and coverage data.

### Analysis and Manifest --> Model

- **Type**: Compile/runtime.
- **Reason**: Analysis emits `SourceAnalysis`, `MutationSite`, and `MutationScope` data; manifest operations parse and serialize `DifferentialManifest` and scopes.

### Selection --> Coverage, Manifest, Model

- **Type**: Compile/runtime.
- **Reason**: Selection compares the target's scopes with its embedded manifest and partitions mutation sites using parsed line coverage.

### Exec --> Model, Report, CLI contracts

- **Type**: Compile/runtime.
- **Reason**: Process and worker execution exchange job/result records, use progress callbacks, and run tests through `ITestCommandExecutor`.

### Tests --> Mutate4CSharp production project

- **Type**: Test/project reference.
- **Reason**: The test project references the executable project to verify its public and injectable behavior.

## External Dependencies

Versions below are resolved versions from the two `packages.lock.json` files. License metadata is not recorded in those lock files and was not independently resolved here.

| Dependency | Version | Purpose | License |
|------------|---------|---------|---------|
| Microsoft.CodeAnalysis.CSharp | 4.8.0 | Production Roslyn parser, syntax trees, compilation, and semantic model. | Not stated in repository lock file |
| Microsoft.CodeAnalysis.BannedApiAnalyzers | 3.3.4 | Build-time banned API analysis. | Not stated in repository lock file |
| Microsoft.CodeAnalysis.NetAnalyzers | 9.0.0 | .NET code analysis during build. | Not stated in repository lock file |
| StyleCop.Analyzers | 1.2.0-beta.556 | C# style analysis during build. | Not stated in repository lock file |
| Microsoft.NET.Test.Sdk | 17.8.0 | Test host and test execution integration. | Not stated in repository lock file |
| xunit | 2.5.3 | Test framework. | Not stated in repository lock file |
| xunit.runner.visualstudio | 2.5.3 | Visual Studio/.NET test runner adapter. | Not stated in repository lock file |
| coverlet.collector | 6.0.0 | Emits coverage from test runs for Cobertura parsing. | Not stated in repository lock file |
| FluentAssertions | 7.0.0 | Test assertions. | Not stated in repository lock file |
| FluentAssertions.Analyzers | 0.34.1 | Test assertion analysis. | Not stated in repository lock file |

### Microsoft.CodeAnalysis.CSharp

- **Version**: 4.8.0, direct production reference; `Microsoft.CodeAnalysis.Common` 4.8.0 is resolved transitively.
- **Purpose**: Parses C# source, builds the single-file compilation and supplies the semantic model used by mutation discovery.
- **License**: Not stated in repository lock file.

### .NET test and coverage toolchain

- **Version**: `Microsoft.NET.Test.Sdk` 17.8.0 and `coverlet.collector` 6.0.0; the `dotnet` SDK version is not asserted by the inspected project manifests.
- **Purpose**: Runs the resolved unit-test project, captures TRX results, and produces Cobertura coverage on fresh baseline runs.
- **License**: Not stated in repository lock file.

### Test framework and assertions

- **Version**: xUnit 2.5.3, xUnit Visual Studio runner 2.5.3, FluentAssertions 7.0.0, FluentAssertions.Analyzers 0.34.1.
- **Purpose**: Implements the production project's test suite and assertion checks.
- **License**: Not stated in repository lock file.

### Static analyzers

- **Version**: Microsoft.CodeAnalysis.BannedApiAnalyzers 3.3.4, Microsoft.CodeAnalysis.NetAnalyzers 9.0.0, StyleCop.Analyzers 1.2.0-beta.556.
- **Purpose**: Enforces API, .NET, and C# style checks during development/build; these are not runtime integrations of the CLI.
- **License**: Not stated in repository lock file.

The production project targets `net8.0` and declares `Microsoft.CodeAnalysis.CSharp` 4.8.0 in its project file. Shared build targets contribute analyzer references recorded as direct lock-file dependencies. The test project also targets `net8.0` and references the production project. No network service, database, or hosted third-party service dependency is evidenced in the architecture inputs.