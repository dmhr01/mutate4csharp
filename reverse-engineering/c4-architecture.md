# C4 Architecture Model

> C4 views describe the implemented command-line tool. The product has no network-facing service or database.

## Level 1: System Context

```mermaid
C4Context
  title System Context - mutate4csharp
  Person(user, "Developer or CI", "Selects a C# source file and invokes mutation testing")
  System(tool, "mutate4csharp", "Analyzes one C# file, runs tests for covered mutants, and reports outcomes")
  System_Ext(dotnet, ".NET SDK and test infrastructure", "Builds projects and executes dotnet test")
  System_Ext(target, "Target C# repository", "Source, project files, and matching unit-test project")
  Rel(user, tool, "Runs CLI and reads report")
  Rel(tool, target, "Reads source/project files; may update embedded manifest")
  Rel(tool, dotnet, "Invokes test and coverage processes")
  Rel(dotnet, target, "Builds and tests the selected test project")
```

| Element | Type | Description |
|---------|------|-------------|
| Developer or CI | Person | Supplies one target `.cs` file and CLI options; receives stdout/stderr and an exit code. |
| mutate4csharp | System | Single-process .NET 8 mutation-testing CLI. |
| .NET SDK and test infrastructure | External | `dotnet test`, MSBuild, VSTest, and Coverlet collector execution available in the local environment. |
| Target C# repository | External | The source tree being analyzed and copied for isolated mutant runs. |

## Level 2: Containers

```mermaid
C4Container
  title Containers - mutate4csharp
  Person(user, "Developer or CI", "Starts the CLI")
  System_Boundary(system, "mutate4csharp solution") {
    Container(cli, "Mutate4CSharp", "C# / .NET 8 executable", "CLI parsing, Roslyn analysis, coverage orchestration, mutant execution, and reporting")
    Container(tests, "Mutate4CSharp.Tests", "C# / xUnit", "Build/test-time tests referencing the executable assembly")
  }
  System_Ext(repository, "Target repository", "C# source and project/test project files")
  System_Ext(dotnet, ".NET SDK / test runner", "Builds and runs dotnet test plus Coverlet")
  System_Ext(temp, "System temporary storage", "Isolated worker repository copies")
  Rel(user, cli, "Invokes with file path and options")
  Rel(cli, repository, "Reads target and project files; writes embedded manifest when requested/clean")
  Rel(cli, dotnet, "Runs baseline and mutant test commands")
  Rel(dotnet, repository, "Builds and tests selected project")
  Rel(cli, temp, "Creates and removes worker copies")
  Rel(tests, cli, "References executable assembly for automated tests")
```

| Container | Technology | Type | Purpose |
|-----------|-----------|------|---------|
| Mutate4CSharp | C#, .NET 8, Roslyn 4.8.0 | Executable | One CLI process with ten source modules in one application project. |
| Mutate4CSharp.Tests | C#, xUnit 2.5.3, Coverlet collector 6.0.0 | Test project | Tests the executable assembly; it is not deployed or started as part of normal CLI use. |
| Target repository | C# project files and source | External filesystem | Input source and unit-test project; worker copies preserve relative repository layout. |
| .NET SDK / test runner | `dotnet`, MSBuild, VSTest, Coverlet | External process/tooling | Builds/runs baseline and mutant tests and emits TRX/Cobertura artifacts. |
| System temporary storage | Host filesystem | External resource | Holds per-run isolated worker copies, removed during worker cleanup. |

## Level 3: Components

### Mutate4CSharp executable

```mermaid
C4Component
  title Components - Mutate4CSharp
  Container_Boundary(cli, "Mutate4CSharp executable") {
    Component(entry, "Program and CLI", "Program.cs, Cli/*", "Parse arguments, validate modes, wire and dispatch execution")
    Component(engine, "Engine", "Engine/*", "Resolve invocation context, baseline, plan, and outcome")
    Component(project, "Project", "Project/*", "Resolve source, owning project, and unit-test project")
    Component(analysis, "Analysis", "Analysis/*", "Parse C# and collect mutation sites/scopes using Roslyn")
    Component(selection, "Selection", "Selection/*", "Select sites by manifest, line, and coverage")
    Component(coverage, "Coverage", "Coverage/*", "Run/reuse baseline coverage and parse Cobertura/TRX")
    Component(exec, "Exec", "Exec/*", "Spawn commands; create worker copies; run mutant jobs in parallel")
    Component(manifest, "Manifest", "Manifest/*", "Read, hash, serialize, and update embedded differential manifest")
    Component(report, "Report", "Report/*", "Format outcome and optional progress")
    Component(model, "Model", "Model/*", "Invocation, coverage, mutation, and result records")
  }
  Rel(entry, engine, "Dispatches valid request through CLI application")
  Rel(engine, project, "Resolves target and test project")
  Rel(engine, analysis, "Analyzes selected source")
  Rel(engine, coverage, "Runs or reuses baseline coverage")
  Rel(engine, selection, "Plans selected mutation sites")
  Rel(engine, exec, "Runs selected mutants")
  Rel(engine, manifest, "Reads/writes embedded scope metadata")
  Rel(engine, report, "Writes progress and final outcome")
  Rel(analysis, manifest, "Strips marker and hashes scope metadata")
  Rel(analysis, model, "Produces sites and source-analysis values")
  Rel(selection, model, "Consumes and partitions mutation sites")
  Rel(coverage, exec, "Runs test process")
  Rel(exec, model, "Consumes jobs and produces mutant results")
  Rel(report, model, "Formats model results")
```

| Component | Technology | Responsibility |
|-----------|-----------|----------------|
| Program and CLI | C# | Process entry point, argument parsing/validation, CLI composition. |
| Engine | C# | Coordinates context creation, scan/update short-circuits, baseline gates, mutation planning, and exit codes. |
| Project | C# / XML / filesystem | Finds the owning `.csproj` and a matching test project by project-reference closure. |
| Analysis | Roslyn C# | Syntax/semantic analysis, site generation, and scope discovery. |
| Selection | C# | Applies differential, source-line, and coverage filters. |
| Coverage | C# / Cobertura XML / TRX | Runs or reuses coverage and maps positive-hit lines to source paths. |
| Exec | C# / .NET process and filesystem APIs | Executes test commands and isolated mutants using temporary repository copies and parallel workers. |
| Manifest | C# / source text | Persists versioned differential scope metadata in the analyzed source file. |
| Report | C# / text streams | Emits scan, progress, and mutation summaries. |
| Model | C# records | Carries arguments, source analysis, mutation jobs/results, coverage, and test-run data. |

## Level 4: Code (selective)

```mermaid
classDiagram
  class Program {
    +Main(args) int
  }
  class CliApplication {
    +Execute(args) int
  }
  class CliExecution {
    +Execute(parsed) int
  }
  class MutationCatalog {
    +Analyze(file) SourceAnalysis
    +Discover(files) IReadOnlyList
  }
  class ITestCommandExecutor {
    <<interface>>
    +RunTests(projectRoot, timeoutMillis) TestRun
    +WithCommand(command) ITestCommandExecutor
    +WithTestProject(path) ITestCommandExecutor
  }
  class ICoverageRunner {
    <<interface>>
    +GenerateCoverage(module) CoverageRun
    +GenerateCoverage(module, reuseCoverage) CoverageRun
  }
  class MutationSite {
    +File string
    +LineNumber int
    +Start int
    +End int
    +OriginalText string
    +ReplacementText string
    +ScopeId string
  }
  Program --> CliApplication
  CliApplication --> CliExecution
  CliExecution --> MutationCatalog
  CliExecution --> ITestCommandExecutor
  CliExecution --> ICoverageRunner
  MutationCatalog --> MutationSite
```