# API Documentation

## REST APIs

N/A — `mutate4csharp` is a command-line executable and exposes no REST or network endpoints in the inspected architecture evidence.

## Internal APIs

These are public C# contracts within the executable project, primarily useful for CLI invocation and dependency injection/testing. The user-facing interface is the command line described below.

### `Microsoft.Mutate4CSharp.Program`

- **Methods**: `static int Main(string[] args)`.
- **Parameters**: `args` is the process argument vector; null is rejected.
- **Return Types**: Returns the CLI exit code; delegates to `Cli.Main.Run` with the current directory and console streams, and invokes process termination for non-zero exits.

### `Microsoft.Mutate4CSharp.Cli.Main`

- **Methods**: `static int Run(string[] args, string projectRoot, TextWriter output, TextWriter error)`; overload additionally accepts `ITestCommandExecutor executor`; `static string Usage()`; `static void ExitIfNeeded(int exit, Action<int> exiter)`.
- **Parameters**: `projectRoot` is the workspace/repository root; output/error are caller-provided streams; the optional executor is the test-process seam.
- **Return Types**: `Run` returns the process exit code; `Usage` returns CLI help; `ExitIfNeeded` invokes the supplied exit action only for non-zero codes.

### `Microsoft.Mutate4CSharp.CliArguments`

- **Methods**: Public sealed record constructor with fields `Mode`, `FileArgs`, `Lines`, `Scan`, `UpdateManifest`, `ReuseCoverage`, `SinceLastRun`, `MutateAll`, `TimeoutFactor`, `MutationWarning`, `MaxWorkers`, `TestCommand`, and `Verbose`.
- **Parameters**: `FileArgs` holds explicit target arguments; `Lines` is the selected source-line set; the booleans select CLI modes/filters; numeric fields control timeout, warning threshold, and parallelism; `TestCommand` is an optional command override.
- **Return Types**: Immutable record-style request value. `CliMode` is `ExplicitFiles` or `Help`.

### `Microsoft.Mutate4CSharp.ITestCommandExecutor`

- **Methods**: `TestRun RunTests(string projectRoot, long timeoutMillis)`; `ITestCommandExecutor WithCommand(string command)`; `ITestCommandExecutor WithTestProject(string testProjectPath)`.
- **Parameters**: `projectRoot` is the test process working directory; non-positive timeout is unbounded; `command` is a verbatim shell override; `testProjectPath` scopes the default `dotnet test` command.
- **Return Types**: `TestRun` captures exit code, combined output, duration, and timeout state. The two `With...` defaults return the current executor unless the implementation supports the requested configuration.

### `Microsoft.Mutate4CSharp.Coverage.ICoverageRunner`

- **Methods**: `CoverageRun GenerateCoverage(ModuleResolution module)`; `CoverageRun GenerateCoverage(ModuleResolution module, bool reuseCoverage)`.
- **Parameters**: `module` is the resolved production/test project pair; `reuseCoverage` requests use of the newest existing Cobertura report rather than a fresh collection run.
- **Return Types**: `CoverageRun` carries the baseline (null on the direct reuse adapter path), parsed report, reuse/report-availability flags, and executed test count. The engine's `BaselineRunner` runs baseline tests separately when reusing coverage.

### `Microsoft.Mutate4CSharp.Exec.ICommandExecutor`

- **Methods**: `CommandResult Run(IReadOnlyList<string> command, string workingDirectory)`; overload adds `long timeoutMillis`.
- **Parameters**: `command` is a tokenized executable/argument list; `workingDirectory` is the process working directory; non-positive timeout is unbounded.
- **Return Types**: `CommandResult` contains exit code, merged output, duration, and timeout status. The timeout overload defaults to the unbounded overload for test stubs.

### `Microsoft.Mutate4CSharp.Exec.IWorkspaceManager`

- **Methods**: `WorkerWorkspaces CreateWorkerWorkspaces(string copyRoot, int workerCount)`.
- **Parameters**: `copyRoot` is the repository/workspace tree to copy; `workerCount` is the requested number of isolated copies.
- **Return Types**: `WorkerWorkspaces` owns the worker roots and run-directory cleanup.

### `Microsoft.Mutate4CSharp.Report.IProgressReporter`

- **Methods**: `BaselineStarting(string moduleRoot)`; `BaselineFinished(TestRun baseline)`; `RunStarting(int totalMutations, int workerCount)`; `MutationStarting(int workerIndex, MutationJob job)`; `MutationFinished(int workerIndex, MutationResult result)`.
- **Parameters**: Events carry the baseline directory/result, run size, 1-based worker index, and job/result values.
- **Return Types**: All methods are callbacks returning `void`.

## Command-Line Interface

The executable accepts one `.cs` target file. `--help` prints usage. Options documented in the README include:

| Option | Behavior |
|--------|----------|
| `--scan` | Prints discovered sites and changed-scope markers without baseline, coverage, or mutant execution. |
| `--update-manifest` | Rewrites the embedded manifest without running tests or coverage. |
| `--reuse-coverage` | Runs the baseline using an existing coverage report if present; warns that it may be stale. |
| `--lines N,...` | Restricts the target sites to the supplied source lines. |
| `--since-last-run` | Selects sites in declaration scopes changed since the embedded manifest. |
| `--mutate-all` | Ignores the manifest and selects all covered sites. |
| `--mutation-warning N` | Sets the selected-site warning threshold; default is 50. |
| `--max-workers N` | Caps isolated worker count; default is half available processors, minimum 1. |
| `--timeout-factor N` | Sets mutant timeout as a multiple of baseline duration; default is 10. |
| `--test-command CMD` | Overrides the test command; discovered sites are treated as covered unless external coverage is available. |
| `--verbose` | Prints live worker progress. |

`--update-manifest` is incompatible with scan, reuse-coverage, line-selection, differential-selection, and mutate-all flags. `--lines` cannot be combined with `--since-last-run` or `--mutate-all`; scan cannot be combined with since-last-run, mutate-all, or reuse-coverage; since-last-run cannot be combined with mutate-all.

Exit codes documented by the README and engine are `0` for success/no covered sites/all mutants killed, `1` for command-line usage errors, `2` for missing owning/test projects or a failed baseline, and `3` when a mutant survives.

## Data Models

### `MutationSite`

- **Fields**: `File`, 1-based `LineNumber`, source span `Start`/`End`, `OriginalText`, `ReplacementText`, human-readable `Description`, `ScopeId`, `ScopeKind`, and scope start/end lines.
- **Relationships**: Belongs to a `SourceAnalysis`; is selected into a `MutationJob` and referenced by a `MutationResult`.
- **Validation**: The record documents span start as inclusive and end as exclusive; scope and line values are generated by analysis. No separate validation API is exposed by the record.

### `SourceAnalysis`

- **Fields**: Manifest-free source text, discovered mutation sites, declaration scopes, and aggregate module hash.
- **Relationships**: Produced by `MutationCatalog`; supplies scan, selection, and manifest writing.
- **Validation**: Sites and scopes are generated from the target syntax tree; the module hash is derived from scopes.

### `ModuleResolution`

- **Fields**: `Status` (`Resolved`, `NoOwningProject`, or `NoTestProject`), optional production project name/path, and optional test project path.
- **Relationships**: Produced by `ModuleResolver`; consumed by baseline and coverage execution.
- **Validation**: Factory methods create either the resolved state or one of the two typed not-found states; missing resolution is mapped by the CLI to exit code 2.

### `DifferentialManifest` and `MutationScope`

- **Fields**: Manifest version, aggregate module hash, and scope list; each scope has an identifier, kind, start/end lines, and semantic hash.
- **Relationships**: Serialized as a footer in the target source and compared by `DifferentialSelector` to determine changed scopes.
- **Validation**: Format/version parsing and hashing are handled by manifest codecs/support; exact serialized format is owned by those classes.

### `TestRun`, `MutationResult`, and `MutantResultSummary`

- **Fields**: `TestRun` has exit code, output, duration, and timeout flag. `MutationResult` references a site and records killed status, duration, timeout, order, and total jobs. `MutantResultSummary` groups source file, baseline, diagnostics, uncovered sites, and mutant results.
- **Relationships**: Produced by process/worker execution and consumed by engine outcome/report formatting.
- **Validation**: A test run passes only when exit code is zero and it did not time out; a mutation is classified killed when its test run fails or times out.