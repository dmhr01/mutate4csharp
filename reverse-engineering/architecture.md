# System Architecture

## Overview

`mutate4csharp` is a .NET 8 command-line mutation-testing tool distributed as a single executable project. It accepts one C# source file, uses Roslyn to discover mutation sites and scope metadata, runs the owning unit-test project for a baseline and line coverage, then tests covered mutants in parallel against isolated repository copies. It prints a textual report and returns a process exit code; it is not a hosted service.

The solution contains 2 projects, 10 source modules, 141 C# files, and 42 test C# files. Counts are reused from `reverse-engineering/_recon.md`; a source module is an immediate feature directory under `src/Mutate4CSharp`.

## Architecture Diagram

```mermaid
graph TD
    User[Developer or CI] -->|CLI arguments| Program[Program.Main]
    Program --> Cli[CLI parsing and application]
    Cli --> Engine[Execution orchestration]
    Engine --> Project[Project resolution]
    Engine --> Analysis[Roslyn analysis]
    Engine --> Selection[Line, coverage, and differential selection]
    Engine --> Coverage[Baseline and coverage]
    Engine --> Exec[Process and isolated workers]
    Engine --> Manifest[Embedded manifest]
    Engine --> Report[Text report and progress]
    Analysis --> Manifest
    Coverage --> Exec
    Selection --> Manifest
    Project --> FileSystem[Workspace files and project manifests]
    Analysis --> Source[Target C# source]
    Coverage --> TestProcess[dotnet test and Coverlet]
    Exec --> TestProcess
    TestProcess --> TestProject[Resolved unit-test project]
    Exec --> Temp[Temporary worker copies]
    Manifest --> Source
    Report --> User
```

## Components

### Program and CLI

- **Purpose**: `Program.Main` passes the process arguments, current directory, standard streams, and a production test executor into the CLI. `CliApplication` parses the request, wires collaborators, and hands valid requests to `CliExecution`.
- **Dependencies**: Engine, process execution, coverage runner, project layout, report/progress output.
- **Type**: Application.

### Engine

- **Purpose**: `ExecutionContext` resolves the target and owning/test projects and analyzes the source. `CliExecution` handles scan and manifest-only modes, baseline validation, mutation planning, and exit status. `MutationRunPlanner` applies differential, line, and coverage selection.
- **Dependencies**: Analysis, Project, Selection, Coverage, Exec, Manifest, Report, Model.
- **Type**: Application.

### Analysis

- **Purpose**: `RoslynSourceCompiler` parses the target source and obtains a semantic model using framework references. `MutationCatalog` and `AstMutationScanner` collect supported mutation sites and scopes; `AstMutationSiteFactory` computes replacements using syntax and semantic types.
- **Dependencies**: `Microsoft.CodeAnalysis.CSharp`, Manifest, Model, .NET runtime framework assemblies.
- **Type**: Application.

### Project

- **Purpose**: `ProjectLayout` and `ModuleResolver` resolve the input file to its nearest production `.csproj` and locate a matching `.Tests` or `.UnitTests` project whose project-reference closure includes it.
- **Dependencies**: Workspace filesystem and project XML; Model. `ChangedFileDetector` is a utility that can use `git status --porcelain`, but it is not part of the CLI execution path evidenced here.
- **Type**: Infrastructure.

### Coverage

- **Purpose**: `CoverageRunner` performs the fresh baseline with `dotnet test --collect:XPlat Code Coverage`, or reuses the newest existing Cobertura report. `CoberturaLineCoverageParser` maps covered source lines to normalized absolute paths; TRX output supplies the executed-test count.
- **Dependencies**: Exec, Project, Model, test project, Coverlet collector output.
- **Type**: Infrastructure.

### Selection and Manifest

- **Purpose**: Selection filters mutation sites by requested lines, embedded differential manifest, and coverage. Manifest services parse, hash, serialize, strip, and update the version-1 marker embedded in the target source file.
- **Dependencies**: Model; Manifest services use the source file system.
- **Type**: Model.

### Execution

- **Purpose**: Exec starts test processes, captures output and timeout results, creates per-worker copies of the repository under the system temporary directory, and runs mutant jobs through a shared parallel queue. Each worker changes one source span, invokes the test command on its private copy, then restores the copied file.
- **Dependencies**: .NET process, filesystem, temporary-directory APIs; `dotnet test` and the resolved test project; Model and Report progress interfaces.
- **Type**: Infrastructure.

### Report and Model

- **Purpose**: Model contains immutable request/result/value records. Report formats stdout summaries and optional progress output; outcome writing persists the manifest only on clean/no-mutant outcomes.
- **Dependencies**: Engine and Model; standard output/error streams.
- **Type**: Model.

### Test Project

- **Purpose**: `Mutate4CSharp.Tests` validates the executable assembly with xUnit, FluentAssertions, and Coverlet. It is a build/test-time project, not a production runtime service.
- **Dependencies**: `Mutate4CSharp` project reference and test packages.
- **Type**: Test.

## Data Flow

```mermaid
sequenceDiagram
    actor User as Developer or CI
    participant CLI as Program and CLI
    participant Engine as CliExecution
    participant Resolver as ProjectLayout and ModuleResolver
    participant Analyzer as MutationCatalog and Roslyn
    participant Coverage as CoverageRunner
    participant Workers as Parallel worker pool
    participant Tests as dotnet test process
    participant Output as Report and manifest
    User->>CLI: Target .cs file and options
    CLI->>Engine: Parsed request
    Engine->>Resolver: Resolve target and test project
    Resolver-->>Engine: Project pair or typed not-found result
    Engine->>Analyzer: Analyze target syntax and manifest
    Analyzer-->>Engine: Sites, scopes, semantic model results
    alt Scan or update-manifest mode
        Engine->>Output: Render scan or update embedded marker
    else Mutation mode
        Engine->>Coverage: Run baseline with coverage, reuse coverage, or custom command
        Coverage->>Tests: dotnet test / selected test command
        Tests-->>Coverage: Exit, output, TRX, and Cobertura XML
        Coverage-->>Engine: Baseline result and coverage by source line
        Engine->>Workers: Selected covered mutation jobs
        loop Each parallel worker job
            Workers->>Workers: Mutate one file in a temporary repository copy
            Workers->>Tests: Run tests against that worker copy
            Tests-->>Workers: Exit, output, duration, and timeout state
            Workers->>Workers: Restore the copied source file
        end
        Workers-->>Engine: Ordered killed/survived results
        Engine->>Output: Write report and clean-run manifest when applicable
    end
    Output-->>User: stdout/stderr and exit code
```

## Integration Points

- **External APIs**: None. There are no HTTP endpoints or network service clients in the CLI execution path.
- **Databases**: None.
- **Third-party Services**: None at runtime. The application invokes local `dotnet test`; the test project uses Coverlet's `XPlat Code Coverage` collector and reads its Cobertura XML output. A `--test-command` value is run through the platform shell (`cmd.exe /c` on Windows; `/bin/sh -lc` elsewhere).
- **Files and processes**: Reads the selected `.cs` file and project XML; may update the embedded manifest in that file; reads TRX/Cobertura results beneath the test project's `TestResults`; creates and cleans worker copies under the system temp directory; writes report/progress to standard output/error.

## Infrastructure

- **Stacks/Deployments**: .NET SDK 8.0.406 (configured with feature-band roll-forward), target framework `net8.0`, Roslyn C# 4.8.0, and a single executable application project. CI/build execution is via GitHub Actions and `dotnet` tooling; no service deployment configuration is evidenced.
- **Deployment Model**: Local or CI command-line process. A run requires a usable .NET SDK/runtime and a target project with a discoverable unit-test project for normal mutation mode. No database or persistent service is provisioned.