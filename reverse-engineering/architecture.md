# System Architecture

## Overview

`mutate4csharp` is a .NET 8 command-line mutation-testing tool for C# source. It accepts one explicit `.cs` target, analyzes that file with Roslyn, resolves its owning production project and matching unit-test project, and runs a baseline followed by tests for each selected mutant. Coverage from Coverlet/Cobertura filters out uncovered mutation sites. The optional scan and manifest-update modes avoid test execution; embedded scope manifests allow later runs to select changed declarations.

The solution contains **2 solution projects**: the executable production project and its test project. The production project has **10 modules** (immediate source subdirectories), and the test tree contains **42 C# files**. These counts are reused from `reverse-engineering/_recon.md`.

## Architecture Diagram

```mermaid
graph TD
  Developer[Developer or CI] -->|CLI arguments| Program[Program entry point]
  Program --> Cli[CLI parsing and application]
  Cli --> Engine[Execution orchestration]
  Engine --> Project[Project and test-project resolution]
  Engine --> Analysis[Roslyn analysis and mutation catalog]
  Analysis --> Manifest[Embedded manifest support]
  Engine --> Selection[Line, differential, and coverage selection]
  Selection --> Coverage[Coverage report lookup]
  Engine --> CoverageRun[Baseline and coverage runner]
  CoverageRun --> Exec[External process execution]
  Engine --> Workers[Isolated mutation execution]
  Workers --> Exec
  Workers --> Copies[Temporary workspace copies]
  Exec --> Dotnet[.NET SDK and dotnet test]
  Dotnet --> TestProject[Resolved target test project]
  Coverage --> Cobertura[Cobertura XML report]
  Engine --> Report[Text report and progress]
  Engine --> Manifest
  Manifest --> Target[Target source file manifest footer]
```

## Components

### CLI (`Cli` and root entry point)

- **Purpose**: `Program.Main` supplies process arguments, current directory, and console streams to `Cli.Main`; `CliApplication` parses and validates requests, then delegates runnable requests to the engine.
- **Dependencies**: `Engine`, `Coverage`, `Exec`, `Project`, and `Report` for production wiring; injectable executor, coverage, workspace, and progress interfaces for tests.
- **Type**: Application.

### Engine (`Engine`)

- **Purpose**: Builds the per-invocation context, selects scan/manifest-update/normal execution, runs the baseline, coordinates mutation selection and execution, formats outcomes, and maps outcomes to exit codes.
- **Dependencies**: `Analysis`, `Coverage`, `Exec`, `Manifest`, `Model`, `Project`, `Report`, and `Selection`.
- **Type**: Application/orchestration.

### Analysis (`Analysis`)

- **Purpose**: Parses the target with Roslyn, constructs a semantic model, walks syntax for supported mutation sites and declaration scopes, and creates the source analysis and module hash.
- **Dependencies**: `Microsoft.CodeAnalysis.CSharp` and `Manifest`/`Model` contracts.
- **Type**: Domain/application service.

### Coverage (`Coverage`)

- **Purpose**: Runs or reuses test coverage, reads Cobertura line coverage and TRX test counts, and cleans stale coverage output.
- **Dependencies**: `Exec`, `Project`, and `Model`; Coverlet's `XPlat Code Coverage` collector and Cobertura XML are runtime integrations.
- **Type**: Infrastructure adapter.

### Execution (`Exec`)

- **Purpose**: Launches test commands, enforces timeouts, copies the workspace to isolated worker directories, applies one mutation per worker job, executes mutant tests, and aggregates results.
- **Dependencies**: .NET process/task/channel/filesystem APIs, `Model`, `Report`, and `ITestCommandExecutor`.
- **Type**: Infrastructure.

### Project (`Project`)

- **Purpose**: Resolves the target file's nearest owning `.csproj` and a matching `.Tests.csproj` or `.UnitTests.csproj` whose project-reference closure includes it; provides target/layout helpers.
- **Dependencies**: Filesystem and project XML APIs; `Model` resolution records.
- **Type**: Infrastructure/domain resolution.

### Manifest (`Manifest`)

- **Purpose**: Reads, strips, serializes, hashes, and writes the differential manifest embedded at the end of the target source file.
- **Dependencies**: `Model` and .NET text/hash/filesystem APIs.
- **Type**: Infrastructure/domain support.

### Selection (`Selection`)

- **Purpose**: Applies differential-scope, line, and coverage filters, and formats the lightweight scan output.
- **Dependencies**: `Coverage`, `Manifest`, and `Model`.
- **Type**: Domain/application service.

### Report (`Report`)

- **Purpose**: Formats the final killed/survived/uncovered report and optional live worker progress.
- **Dependencies**: `Model` and text/console abstractions.
- **Type**: Presentation.

### Model (`Model`)

- **Purpose**: Carries mutation sites, analysis, manifests, module resolution, coverage, test-run, job, and result data between modules.
- **Dependencies**: .NET base types only.
- **Type**: Model.

### Tests (`tests/Mutate4CSharp.Tests`)

- **Purpose**: Unit and integration verification for production behavior, including the process, coverage, and project-resolution boundaries.
- **Dependencies**: Production project, xUnit, FluentAssertions, test SDK, and Coverlet collector.
- **Type**: Test.

## Data Flow

```mermaid
sequenceDiagram
  actor User as Developer or CI
  participant Program as Program.Main
  participant CLI as CliApplication
  participant Engine as CliExecution
  participant Context as ExecutionContext
  participant Analysis as MutationCatalog and Roslyn
  participant Project as ModuleResolver
  participant Baseline as BaselineRunner and CoverageRunner
  participant Selector as MutationRunPlanner
  participant Workers as Isolated worker pool
  participant Target as Target source and test project
  participant Report as Report formatter

  User->>Program: Invoke with target and options
  Program->>CLI: Run(args, current directory, streams)
  CLI->>CLI: Parse and validate arguments
  CLI->>Engine: Execute parsed request
  Engine->>Context: Create invocation context
  Context->>Project: Resolve target project/test project
  Context->>Analysis: Analyze target syntax and scopes
  Analysis-->>Context: SourceAnalysis
  Context-->>Engine: Target, resolution, analysis, executor
  alt scan mode
    Engine->>Report: Format scan sites and changed-scope markers
    Report-->>User: Scan output; exit 0
  else update manifest mode
    Engine->>Target: Write refreshed manifest footer
    Engine-->>User: Confirmation; exit 0
  else normal mutation run
    Engine->>Project: Check resolved production/test project
    Engine->>Baseline: Run baseline and generate or reuse coverage
    Baseline->>Target: Run selected unit tests with dotnet test
    Target-->>Baseline: Test outcome and optional Cobertura/TRX files
    Baseline-->>Engine: Baseline result and line coverage
    Engine->>Selector: Apply differential, line, and coverage filters
    Selector-->>Engine: Covered and uncovered mutation sites
    Engine->>Workers: Run covered mutants in isolated copies
    Workers->>Target: Mutate copied source and run copied test project
    Target-->>Workers: Test outcome per mutant
    Workers-->>Engine: Ordered mutation results
    Engine->>Target: Write manifest only for a clean outcome
    Engine->>Report: Format baseline, diagnostics, mutants, and summary
    Report-->>User: Report and exit code
  end
```

## Integration Points

- **External APIs**: N/A — this is a local CLI and exposes no HTTP, RPC, or other network API.
- **Databases**: N/A — no database integration is present in the routed architecture evidence.
- **Third-party Services**: No hosted service dependency. The tool invokes the local .NET SDK (`dotnet test`), consumes the Coverlet `XPlat Code Coverage` collector output in Cobertura format, and reads TRX test results. Roslyn supplies C# parsing and semantic analysis.
- **Filesystem contracts**: Reads the target source and project files; writes the embedded manifest footer on explicit update or clean mutation outcomes; reads coverage/TRX results; creates and cleans temporary isolated worker copies.

## Infrastructure

- **Stacks/Deployments**: .NET 8 executable; C# project built with the .NET SDK. The solution includes the production CLI and its test project.
- **Deployment Model**: Standalone command-line process run locally or in CI against a working C# repository. No server, container, or hosted deployment is defined in the inspected architecture evidence.