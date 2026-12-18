# Business Overview

## Business Context Diagram

```mermaid
graph TD
    Operator["Tool operator"] -->|CLI request and one .cs target| Tool["mutate4csharp"]
    Tool -->|analyzes source and discovers mutation sites| Source["Target C# source file"]
    Tool -->|resolves owning project| Project["Owning .NET project"]
    Project --> Tests["Resolved unit-test project"]
    Tool -->|baseline tests and coverage collection| Tests
    Tests -->|test results and Cobertura coverage| Tool
    Tool -->|runs selected mutants| Tests
    Tool -->|prints killed, survived, uncovered outcomes| Operator
    Tool -->|writes on clean completion| Manifest["Embedded differential manifest"]
```

The diagram represents the documented CLI and project interactions; it does not imply a separate customer or organizational workflow. The tool targets one C# file, resolves the related test project, and emits mutation results. [README](../README.md) · [Design decisions](../docs/decisions.md)

## Business Description

- **Domain**: back-end (.NET/C# solution)
- **Description**: A standalone mutation-testing tool for C# projects. It introduces supported source changes (mutants) into one requested `.cs` file and runs the owning project's unit tests to show which changes the tests detect. The implementation is a faithful C# port of `mutate4java`, with Roslyn, Coverlet/Cobertura, and `dotnet test` / MSBuild as ecosystem adapters. [README](../README.md) · [Feature requirements](../docs/features/mutate4csharp-port.md) · [Design decisions](../docs/decisions.md)
- **Key Transactions**: These are tool operations described by the CLI, not inferred end-user business processes.
  - **Analyze a target**: Accept one `.cs` file, locate supported AST mutation sites, and associate them with declaration scopes. [README](../README.md) · [Mutation catalog](../src/Mutate4CSharp/Analysis/MutationCatalog.cs)
  - **Establish baseline and coverage**: Run the resolved unit-test project before mutation; collect line coverage and stop on a failing baseline. Missing test-project resolution or zero executed unit tests is a fail-fast condition in the locked design. [README](../README.md) · [Design decisions](../docs/decisions.md)
  - **Select mutation work**: Restrict sites using requested line numbers, coverage, and (when requested) declaration-scope changes relative to the embedded manifest. [README](../README.md) · [Mutation run planner](../src/Mutate4CSharp/Engine/MutationRunPlanner.cs)
  - **Evaluate mutants**: Apply selected mutations in isolated worker copies and rerun the test command; classify outcomes as killed, survived, timed out, or uncovered/skipped. [README](../README.md) · [Mutation result model](../src/Mutate4CSharp/Model/MutationResult.cs)
  - **Report and record a clean run**: Print per-site results and a summary; write or refresh the embedded manifest when no mutants need running or all executed mutants are killed. A surviving mutant does not stamp a clean manifest. [README](../README.md) · [Outcome writer](../src/Mutate4CSharp/Engine/ExecutionOutcomeWriter.cs) · [Report formatter](../src/Mutate4CSharp/Report/ReportFormatter.cs)
  - **Use inspection/maintenance modes**: `--scan` lists mutation sites without running tests, while `--update-manifest` refreshes the manifest without baseline, coverage, or mutant execution. [README](../README.md)
- **Business Dictionary**:
  - **Mutation site**: A source span where the analyzer can substitute supported text, with its source line, replacement, description, and enclosing scope. [Mutation site model](../src/Mutate4CSharp/Model/MutationSite.cs)
  - **Mutant**: A temporary program variant created by applying one mutation site's replacement; its test-run outcome is recorded as killed or survived, with timeout information where applicable. [Mutation result model](../src/Mutate4CSharp/Model/MutationResult.cs)
  - **Killed mutant**: A mutant whose test run fails, indicating that the tests detected that introduced change. [Report formatter](../src/Mutate4CSharp/Report/ReportFormatter.cs)
  - **Survived mutant**: A mutant whose test run does not fail; the tool reports a surviving result and returns exit code `3` when at least one mutant survives. [Design decisions](../docs/decisions.md)
  - **Uncovered mutation site**: A discovered site whose source line is not covered according to the coverage data; it is reported and skipped rather than executed. [README](../README.md) · [Coverage report model](../src/Mutate4CSharp/Model/CoverageReport.cs)
  - **Baseline**: The unmodified target project's test run, which must pass before ordinary mutation evaluation proceeds. [README](../README.md) · [Design decisions](../docs/decisions.md)
  - **Declaration scope**: A tracked source declaration (such as a type or member) used to associate mutation sites with manifest hashes for differential selection. [Design decisions](../docs/decisions.md) · [Mutation catalog](../src/Mutate4CSharp/Analysis/MutationCatalog.cs)
  - **Differential manifest**: An embedded source-file footer containing a format version, module hash, and declaration-scope records; it enables selection of changed scopes on later runs. [README](../README.md) · [Manifest model](../src/Mutate4CSharp/Model/DifferentialManifest.cs)
  - **Coverage**: Line-level execution information read from Cobertura XML and used to distinguish covered sites eligible for mutation from uncovered sites skipped. A custom `--test-command` without external coverage treats discovered sites as covered. [README](../README.md) · [Design decisions](../docs/decisions.md)
  - **Mutation set**: The supported source changes: boolean literal flips, comparison/equality substitutions, arithmetic and conditional-boolean substitutions, unary operator removal, integer `0`/`1` swaps, and reference-valued replacements with `null`. [README](../README.md) · [Design decisions](../docs/decisions.md)

## Component Business Descriptions

### CLI

- **Purpose**: Provides the operator-facing entry point for requesting mutation, scan, or manifest-update operations.
- **Responsibilities**: Parses the single-file target and options, selects the requested mode, and exposes outcomes through process exit codes and text output. [README](../README.md) · [Feature plan](../docs/features/mutate4csharp-port.md)

### Analysis

- **Purpose**: Converts target source code into the mutation opportunities and scope metadata used by the tool.
- **Responsibilities**: Uses Roslyn syntax and semantic analysis to discover supported mutation sites, track declaration scopes, and calculate the module hash. [Mutation catalog](../src/Mutate4CSharp/Analysis/MutationCatalog.cs) · [Design decisions](../docs/decisions.md)

### Model

- **Purpose**: Represents the domain records passed between analysis, selection, execution, and reporting.
- **Responsibilities**: Carries mutation sites and results, coverage lookups, test-run data, and differential-manifest scopes. [Mutation site](../src/Mutate4CSharp/Model/MutationSite.cs) · [Mutation result](../src/Mutate4CSharp/Model/MutationResult.cs) · [Coverage report](../src/Mutate4CSharp/Model/CoverageReport.cs)

### Coverage

- **Purpose**: Determines which discovered mutation sites have execution coverage and may be run.
- **Responsibilities**: Reads Coverlet-produced Cobertura line data and supports reuse of existing coverage according to CLI options. [README](../README.md) · [Design decisions](../docs/decisions.md)

### Selection

- **Purpose**: Narrows discovered sites to the mutation work requested and supported by available evidence.
- **Responsibilities**: Applies line selection, coverage filtering, and differential-manifest scope selection before execution. [README](../README.md) · [Mutation run planner](../src/Mutate4CSharp/Engine/MutationRunPlanner.cs)

### Manifest

- **Purpose**: Supports repeatable, differential mutation runs for a source file.
- **Responsibilities**: Strips the embedded footer before analysis, records scope and module hashes, and writes the updated manifest after a clean run. [README](../README.md) · [Design decisions](../docs/decisions.md) · [Manifest model](../src/Mutate4CSharp/Model/DifferentialManifest.cs)

### Project

- **Purpose**: Connects a requested source file to the .NET project and test project used to evaluate it.
- **Responsibilities**: Resolves the nearest owning `.csproj` and a referencing `<Project>.Tests` or `<Project>.UnitTests` project; the locked design fails fast if the required resolution is unavailable. [README](../README.md) · [Design decisions](../docs/decisions.md)

### Exec

- **Purpose**: Runs baseline and mutant test commands in the target .NET environment.
- **Responsibilities**: Invokes `dotnet test` / MSBuild, gathers test and coverage results, enforces mutant timeouts, and supports isolated parallel worker copies. [README](../README.md) · [Feature plan](../docs/features/mutate4csharp-port.md) · [Design decisions](../docs/decisions.md)

### Engine

- **Purpose**: Orchestrates the mutation run from the passing baseline through final outcome handling.
- **Responsibilities**: Plans selected work, coordinates isolated mutant execution, writes the report, updates the manifest on clean completion, and determines the resulting exit code. [Mutation run planner](../src/Mutate4CSharp/Engine/MutationRunPlanner.cs) · [Outcome writer](../src/Mutate4CSharp/Engine/ExecutionOutcomeWriter.cs)

### Report

- **Purpose**: Makes mutation analysis results legible and machine-processable through stable CLI output and exit codes.
- **Responsibilities**: Prints baseline timing, uncovered sites, killed/survived results, coverage totals, and the final summary. [Report formatter](../src/Mutate4CSharp/Report/ReportFormatter.cs) · [Design decisions](../docs/decisions.md)

<!-- ff-assisted -->