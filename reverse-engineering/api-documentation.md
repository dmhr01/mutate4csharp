# API Documentation

## REST APIs

N/A — the repository implements a command-line executable and contains no HTTP server or REST endpoint declarations.

## CLI

The executable accepts one target `.cs` file, followed by supported options. `--help` prints usage and returns `0`. Usage errors are printed to stderr with usage text on stdout and return `1`.

| Option | Value | Behavior |
|--------|-------|----------|
| `<file.cs>` | Required target path | Analyze one C# source file resolved within the supplied workspace root. |
| `--scan` | None | Print discovered mutation sites without running tests. |
| `--update-manifest` | None | Write/update the embedded differential manifest without running tests. |
| `--reuse-coverage` | None | Reuse the newest existing Cobertura report without refreshing it. |
| `--lines` | Comma-separated positive line numbers | Restrict mutation selection to those source lines. |
| `--since-last-run` | None | Select mutation scopes changed relative to the embedded manifest. |
| `--mutate-all` | None | Ignore the differential manifest and select all eligible sites. |
| `--mutation-warning` | Positive integer; default `50` | Configure the selected-mutation-count warning threshold. |
| `--max-workers` | Positive integer; default `max(1, ProcessorCount / 2)` | Limit parallel mutant workers. |
| `--timeout-factor` | Positive integer; default `10` | Multiplier for baseline duration when computing mutant timeout; effective timeout has a 1,000 ms minimum. |
| `--test-command` | Nonblank command string | Replace the default test command for baseline and mutants; the command is passed to the platform shell. The custom-command path treats coverage as all covered. |
| `--verbose` | None | Emit live worker progress. |
| `--help` | None | Print CLI usage. |

The parser rejects unknown options, blank test commands, invalid positive integers/line lists, and conflicting selection modes. Supported exit codes are `0` for success, scan, manifest update, all-killed, or no eligible covered mutants; `1` for usage errors; `2` for missing owning/test project, failed baseline, or zero executed unit tests on a fresh baseline; and `3` when at least one mutant survives.

## Internal APIs

These are public C# interfaces/classes in the application assembly, used for CLI composition and test seams. They are not network APIs.

### `Microsoft.Mutate4CSharp.Program`

```csharp
public static int Main(string[] args)
```

Uses the current directory as workspace root, writes to `Console.Out`/`Console.Error`, runs the CLI, and invokes process termination for nonzero exit codes.

### `Microsoft.Mutate4CSharp.Cli.Main`

```csharp
public static int Run(string[] args, string projectRoot, TextWriter output, TextWriter error)
public static int Run(string[] args, string projectRoot, TextWriter output, TextWriter error,
    ITestCommandExecutor executor)
public static string Usage()
public static void ExitIfNeeded(int exit, Action<int> exiter)
```

The overload accepting `ITestCommandExecutor` is the injection seam for custom execution/test harnesses. `ExitIfNeeded` invokes the supplied action only for nonzero exit codes.

### `Microsoft.Mutate4CSharp.Cli.CliArgumentsParser`

```csharp
public static CliArguments Parse(string[] args)
```

Returns a validated request or throws `ArgumentException` for invalid syntax/options. The CLI request layer catches that exception and maps it to exit code `1`.

### `Microsoft.Mutate4CSharp.ITestCommandExecutor`

```csharp
TestRun RunTests(string projectRoot, long timeoutMillis)
ITestCommandExecutor WithCommand(string command)
ITestCommandExecutor WithTestProject(string testProjectPath)
```

Runs a test process and returns its exit code, merged output, elapsed milliseconds, and timeout state. A nonpositive timeout means unbounded. Default interface implementations for the two `With...` methods return the same executor; `ProcessTestCommandExecutor` implements overrides for custom shell command and explicit test-project targeting.

### `Microsoft.Mutate4CSharp.Coverage.ICoverageRunner`

```csharp
CoverageRun GenerateCoverage(ModuleResolution module)
CoverageRun GenerateCoverage(ModuleResolution module, bool reuseCoverage)
```

Generates fresh test coverage or reuses the newest Cobertura report for the resolved project pair. Production implementation: `CoverageRunner`.

### `Microsoft.Mutate4CSharp.Exec.ICommandExecutor`

```csharp
CommandResult Run(IReadOnlyList<string> command, string workingDirectory)
CommandResult Run(IReadOnlyList<string> command, string workingDirectory, long timeoutMillis)
```

Runs an argv token list in a working directory and captures merged process output, exit code, duration, and timeout status. The timed overload defaults to the unbounded overload for test doubles; `ProcessCommandExecutor` supplies timeout behavior.

### `Microsoft.Mutate4CSharp.Exec.IWorkspaceManager`

```csharp
WorkerWorkspaces CreateWorkerWorkspaces(string copyRoot, int workerCount)
```

Creates isolated copies for worker execution and returns a disposable workspace handle. Production implementation: `CopiedWorkspaceManager`.

### `Microsoft.Mutate4CSharp.Exec.IWorkerPool`

```csharp
IReadOnlyList<MutationResult> RunAll(IReadOnlyList<MutationJob> jobs)
```

Runs mutation jobs on isolated workers and returns results in run order. Production implementation: `ParallelWorkerPool`.

### `Microsoft.Mutate4CSharp.Analysis.MutationCatalog`

```csharp
SourceAnalysis Analyze(string file)
IReadOnlyList<MutationSite> Discover(IReadOnlyList<string> files)
```

Analyzes source with Roslyn, returning discovered site/scope metadata and a module hash; discovery orders results by file path and source offset.

## Data Models

### `CliArguments`

- **Fields**: `Mode`, `FileArgs`, `Lines`, `Scan`, `UpdateManifest`, `ReuseCoverage`, `SinceLastRun`, `MutateAll`, `TimeoutFactor`, `MutationWarning`, `MaxWorkers`, `TestCommand`, and `Verbose`.
- **Relationships**: Parsed request consumed by `CliApplication` and engine orchestration.
- **Validation**: The parser validates target/mode combinations, option values, and incompatible flags before execution.

### `MutationSite`

- **Fields**: Source `File`, 1-based `LineNumber`, half-open character offsets `Start`/`End`, `OriginalText`, `ReplacementText`, `Description`, and enclosing `ScopeId`, `ScopeKind`, `ScopeStartLine`, and `ScopeEndLine`.
- **Relationships**: Used by selection, mutation jobs, report records, and differential scope metadata.
- **Validation**: Created from Roslyn syntax/semantic analysis; site validity is determined by the mutation factory's supported syntax/type gates.

### `MutationResult`

- **Fields**: `Site`, `Killed`, `DurationMillis`, `TimedOut`, zero-based `Order`, and `TotalJobs`.
- **Relationships**: Aggregated into the final mutation summary and report.
- **Validation**: `Killed` is derived from the mutant test run failing or timing out.

### `TestRun`

- **Fields**: Process `ExitCode`, captured `Output`, `DurationMillis`, and `TimedOut`.
- **Relationships**: Returned by `ITestCommandExecutor`; used for baseline gates and mutant classification.
- **Validation**: `Passed()` is true only when exit code is zero and the run did not time out.

### `CoverageRun`

- **Fields**: Nullable `Baseline`, `Report`, `Reused`, `ReportAvailable`, and `ExecutedTestCount`.
- **Relationships**: Returned by `ICoverageRunner` and consumed by the engine before site selection.
- **Validation**: A reused report has no newly executed baseline and an executed-test count of zero; fresh baseline execution reads its count from TRX.

### `DifferentialManifest`

- **Fields**: `Version`, `ModuleHash`, and a list of mutation `Scopes`.
- **Relationships**: Serialized as a marker embedded in the target source and consumed by differential selection.
- **Validation**: The writer emits format version `1`; scope IDs/hashes are computed from analysis.