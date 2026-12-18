# C4 Architecture Model

> C4 views describe the local CLI and its test/build-tool integrations; the product has no network-service boundary in the inspected evidence.

## Level 1: System Context

```mermaid
C4Context
  title System Context - mutate4csharp
  Person(developer, "C# Developer or CI", "Selects a source file and invokes mutation testing")
  System(mutate4csharp, "mutate4csharp", "Analyzes one C# file, executes selected mutants, and reports outcomes")
  System_Ext(targetRepo, "Target C# repository", "Production project, test project, source files, and project configuration")
  System_Ext(dotnet, ".NET SDK and test toolchain", "dotnet test, MSBuild, and Coverlet collector")
  Rel(developer, mutate4csharp, "Invokes with CLI arguments")
  Rel(mutate4csharp, targetRepo, "Reads project/source files; writes manifest footer; creates isolated copies")
  Rel(mutate4csharp, dotnet, "Runs baseline and mutant test commands")
  Rel(dotnet, targetRepo, "Builds and tests the selected project")
```

| Element | Type | Description |
|---------|------|-------------|
| C# Developer or CI | Person | Supplies a target `.cs` file and options, then consumes text output and exit status. |
| mutate4csharp | System | Local mutation-testing CLI for one C# target file at a time. |
| Target C# repository | External system | The source, owning project, test project, and project configuration being analyzed/tested. |
| .NET SDK and test toolchain | External system | Executes `dotnet test`/MSBuild and provides Coverlet coverage collection. |

## Level 2: Containers

```mermaid
C4Container
  title Containers - mutate4csharp
  Person(developer, "Developer or CI", "Invokes the CLI")
  System_Boundary(system, "mutate4csharp") {
    Container(cli, "CLI process", "C# / .NET 8", "Parses options, analyzes the target, orchestrates baseline and mutant runs, and writes reports/manifests")
  }
  System_Ext(target, "Target repository and test project", "C# source, project files, tests, and generated test artifacts")
  System_Ext(toolchain, ".NET SDK", "dotnet test, MSBuild, and Coverlet collector")
  Rel(developer, cli, "Runs")
  Rel(cli, target, "Reads/writes source and project files; creates temporary worker copies")
  Rel(cli, toolchain, "Starts test/build processes")
  Rel(toolchain, target, "Builds and tests the selected project")
```

| Container | Technology | Type | Purpose |
|-----------|-----------|------|---------|
| CLI process | C# / .NET 8 | Executable | Handles parsing, Roslyn analysis, project resolution, coverage, mutation workers, manifests, and text reporting. |
| Target repository and test project | C# / MSBuild project files | External filesystem input | Provides the target source and the matching project/test project used by baseline and mutant runs. |
| .NET SDK | `dotnet test`, MSBuild, Coverlet | External local toolchain | Builds and executes the selected tests and emits coverage/TRX results. |

## Level 3: Components

### CLI process

```mermaid
C4Component
  title Components - CLI process
  Container_Boundary(cli, "mutate4csharp CLI process") {
    Component(command, "CLI", "CliApplication / Cli.Main", "Parses and validates arguments; selects mode")
    Component(engine, "Execution engine", "CliExecution / CliExecutionFactory", "Coordinates context, baseline, mutation run, and outcome")
    Component(analysis, "Source analysis", "MutationCatalog / RoslynSourceCompiler", "Discovers mutation sites and declaration scopes")
    Component(project, "Project resolution", "ProjectLayout / ModuleResolver", "Resolves owning project and matching test project")
    Component(coverage, "Coverage adapter", "CoverageRunner / CoberturaLineCoverageParser", "Runs or reuses coverage and maps line coverage")
    Component(selection, "Mutation selection", "DifferentialSelector / MutationCoverageFilter", "Applies manifest, line, and coverage filters")
    Component(execution, "Process and worker execution", "Exec", "Runs baseline/test commands in isolated workspace copies")
    Component(manifest, "Manifest support", "ManifestSupport / ManifestWriter", "Reads, hashes, serializes, and writes embedded manifest")
    Component(report, "Reporting", "ReportFormatter / IProgressReporter", "Formats scan, summary, and live progress output")
    Component(model, "Shared model", "Model", "Carries source, module, coverage, job, and result records")
  }
  System_Ext(target, "Target repository and test project", "Source and project files")
  System_Ext(toolchain, ".NET SDK", "dotnet test and Coverlet")
  Rel(command, engine, "Passes parsed request")
  Rel(engine, analysis, "Requests source analysis")
  Rel(engine, project, "Resolves target projects")
  Rel(engine, coverage, "Requests baseline coverage")
  Rel(engine, selection, "Selects covered mutation sites")
  Rel(engine, execution, "Runs baseline and isolated mutants")
  Rel(engine, manifest, "Reads/writes differential manifest")
  Rel(engine, report, "Sends outcomes and progress")
  Rel(analysis, manifest, "Strips footer and hashes scopes")
  Rel(selection, manifest, "Compares scopes with prior manifest")
  Rel(engine, model, "Exchanges invocation/result data")
  Rel(execution, target, "Reads project; creates and mutates worker copies")
  Rel(execution, toolchain, "Starts dotnet test")
  Rel(coverage, toolchain, "Starts dotnet test with coverage collector")
```

| Component | Technology | Responsibility |
|-----------|-----------|----------------|
| CLI | C# | Parses and validates options, handles help/errors, and starts the chosen mode. |
| Execution engine | C# | Orchestrates project checks, baseline, selection, mutant execution, manifest write, and exit status. |
| Source analysis | Roslyn | Parses one target file and discovers supported sites/scopes using syntax and semantic information. |
| Project resolution | .NET filesystem/XML | Locates the nearest owning `.csproj` and a matching referenced test project. |
| Coverage adapter | Coverlet/Cobertura/TRX | Runs or reuses coverage and reads line/test results. |
| Mutation selection | C# | Applies differential, line, and covered-site filters; renders scan selection. |
| Process and worker execution | .NET process/task/channel/filesystem APIs | Runs commands and tests mutants in isolated copies, then orders results. |
| Manifest support | C#/.NET hashing and filesystem APIs | Manages the source-embedded differential manifest. |
| Reporting | C# text writers | Formats final reports and optional progress callbacks. |
| Shared model | C# records/classes | Defines the data exchanged across modules. |

## Level 4: Code (selective)

```mermaid
classDiagram
  class Program {
    +Main(args: string[]) int
  }
  class CliApplication {
    +Execute(args: string[]) int
  }
  class CliExecution {
    +Execute(parsed: CliArguments) int
  }
  class ExecutionContext {
    +Create(parsed, executor, reporter, layout, catalog) ExecutionContext
  }
  class MutationCatalog {
    +Analyze(file: string) SourceAnalysis
    +Discover(files) IReadOnlyList~MutationSite~
  }
  class ModuleResolver {
    +Resolve(file: string) ModuleResolution
  }
  class ICoverageRunner {
    <<interface>>
    +GenerateCoverage(module) CoverageRun
    +GenerateCoverage(module, reuseCoverage: bool) CoverageRun
  }
  class ITestCommandExecutor {
    <<interface>>
    +RunTests(projectRoot: string, timeoutMillis: long) TestRun
    +WithCommand(command: string) ITestCommandExecutor
    +WithTestProject(path: string) ITestCommandExecutor
  }
  class MutationRunPlanner {
    +Run(parsed, context, workspaceRoot, baseline, coverage) MutantResultSummary
  }
  class MutationExecution {
    +Run(repoRoot, sites, timeoutMillis, maxWorkers, reporter, executor) IReadOnlyList~MutationResult~
  }
  class MutationSite {
    +File: string
    +LineNumber: int
    +OriginalText: string
    +ReplacementText: string
    +ScopeId: string
  }
  Program --> CliApplication : delegates through Cli.Main
  CliApplication --> CliExecution : creates and invokes
  CliExecution --> ExecutionContext : resolves invocation
  ExecutionContext --> MutationCatalog : analyzes target
  ExecutionContext --> ModuleResolver : resolves projects
  CliExecution --> ICoverageRunner : baseline coverage
  CliExecution --> ITestCommandExecutor : test execution
  CliExecution --> MutationRunPlanner : selects mutant set
  MutationRunPlanner --> MutationExecution : dispatches covered sites
  MutationCatalog --> MutationSite : discovers
```