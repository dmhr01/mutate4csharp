# mutate4csharp

## Attribution

`mutate4csharp` continues the lineage of Robert C. ("Uncle Bob") Martin's original **mutate4clj**, and
is a faithful C# port of its Java sibling **mutate4java** (the read-only reference tool at
`../mutate4java`). It preserves that tool's class decomposition, CLI contract, report format, and exit
codes while adapting the ecosystem adapters (Roslyn replaces the JDK compiler tree API, Coverlet ->
Cobertura replaces JaCoCo, and `dotnet test` / MSBuild replaces Maven) and persisting differential state
in per-namespace `.metrics/mutate/<namespace>.edn` snapshots instead of source-file comments.

---

`mutate4csharp` is a standalone mutation-testing tool for C# projects.

It targets one C# source file at a time, discovers mutation sites in that file, runs the owning
project's tests, and reports which mutants were killed, survived, timed out, or were skipped because
the target line was uncovered.

Differential state is stored outside source files in `.metrics/mutate/<namespace>.edn` snapshots
(shared with Clojure `uml-viewer`), so source files are never modified on disk.

## What It Does

For a requested C# source file, `mutate4csharp`:

- runs the owning project's tests with Coverlet (Cobertura) coverage enabled
- fails fast if the unmodified baseline is red, no unit test project exists, or zero unit tests run
- discovers supported mutation sites and CLR-named member forms from the Roslyn syntax tree
- loads prior `.metrics/mutate/*.edn` snapshots to skip unchanged `:killed` sites while retrying new,
  changed, uncovered, and previously `:survived` sites
- filters out uncovered mutation sites using the Cobertura XML report
- applies each covered mutation inside isolated worker project copies
- reruns `dotnet test` for each mutant
- prints a differential diagnostics block before running workers
- reports killed and survived mutants in source order
- writes updated `.metrics/mutate/<namespace>.edn` snapshots on both clean (`0`) and survivor (`3`) runs

Mutation runs can be isolated across multiple worker copies of the project so parallel mutants do not
overwrite each other.

## Usage

```bash
# Mutate one C# source file (writes .metrics/mutate/<namespace>.edn snapshots)
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs

# Print a mutation-site scan without running tests or writing snapshots
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs --scan

# Refresh snapshot hashes without running tests (carries forward outcomes for unchanged forms)
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs --update-manifest

# Reuse existing coverage data instead of refreshing it
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs --reuse-coverage

# Restrict mutation to specific lines (preserves snapshot entries outside those lines)
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs --lines 12,18

# Mutate using snapshot differential state explicitly (skips unchanged killed sites)
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs --since-last-run

# Ignore snapshots and mutate all covered sites
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs --mutate-all

# Warn when the selected mutation count is large
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs --mutation-warning 50

# Limit parallel worker count
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs --max-workers 4

# Adjust the mutant timeout multiplier
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs --timeout-factor 15

# Override the test command
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs --test-command "dotnet test --filter Category!=no-mutate"

# Print live worker progress
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Flag.cs --verbose

# Show usage
dotnet run --project src/Mutate4CSharp -c Debug -- --help
```

## Command-Line Options

- `--lines 12,18`
  Restricts mutation to the listed source lines in the requested file while preserving snapshot forms
  and outcomes outside those lines.

- `--scan`
  Bypasses baseline, coverage, and mutant execution. It prints every discovered mutation site, marks
  sites in new or changed forms relative to `.metrics/mutate/*.edn` with `*`, and writes nothing.

- `--update-manifest`
  Refreshes form records and hashes in `.metrics/mutate/<namespace>.edn` for the requested file
  without running baseline tests, coverage, or mutants, carrying forward outcomes only for forms
  whose hash is unchanged.

- `--reuse-coverage`
  Runs the baseline tests without collecting coverage and reuses an existing Cobertura report.

- `--since-last-run`
  Explicitly applies snapshot-based differential selection (skips unchanged `:killed` sites; reruns
  new, changed, and previously `:survived` sites).

- `--mutate-all`
  Ignores `.metrics/mutate/*.edn` snapshots and runs all covered mutation sites.

- `--mutation-warning N`
  Prints a warning when the selected covered mutation count exceeds `N`. The default is `50`.

- `--max-workers N`
  Caps the number of isolated parallel workers. The default is half the available processors, with a
  minimum of `1`.

- `--timeout-factor N`
  Sets the timeout multiplier for each mutant test run and the unchanged-worker check, relative
  to the baseline duration. The default is `10`, with a minimum timeout of one second.

- `--test-command CMD`
  Overrides the baseline, unchanged-worker, and mutant test command. When this is set,
  `mutate4csharp` falls back to treating all discovered sites as covered.

- `--verbose`
  Prints live mutation progress, including worker start and finish lines.

- `--help`
  Prints usage text.

## Targeting Rules

- The tool accepts exactly one `.cs` file target.
- Directory-wide mutation is not supported.
- Test sources are executed, but they are not mutation targets.
- `--update-manifest` may not be combined with `--scan`, `--reuse-coverage`, `--lines`,
  `--since-last-run`, or `--mutate-all`.
- `--lines` may not be combined with `--since-last-run` or `--mutate-all`.
- `--scan` may not be combined with `--since-last-run`, `--mutate-all`, or `--reuse-coverage`.
- `--since-last-run` may not be combined with `--mutate-all`.

## Coverage Filtering

`mutate4csharp` generates Coverlet (Cobertura) coverage during the baseline run and uses line coverage
to skip uncovered mutation sites. Each fresh baseline writes to a new directory:

```text
<workspace>/.metrics/mutate-coverage/<project-key>/<run-id>/
```

The project key hashes the workspace-relative test project path, ignoring case on Windows. The
tool reads only that run's newest `coverage.cobertura.xml` and TRX log. Run directories are retained
for inspection and reuse, not copied into workers. Existing coverage and `TestResults` are left
untouched. A symlink or junction on the tool-owned coverage path is rejected with exit `2`.

With `--reuse-coverage`, the baseline still runs without collecting coverage. The tool reads the
newest `coverage.cobertura.xml` in the selected test project's tool-owned history, falling back to
the newest legacy report in that test project's `TestResults` directory only if no tool-owned
report exists. Reuse never rewrites or deletes the selected report and warns that it may be stale.

If no coverage report is available after a passing baseline, the tool reports incomplete coverage
and treats mutation sites as uncovered rather than executing them. That alone does not change the
all-uncovered exit `0`; a fresh baseline with no recorded executed tests still exits `2`.

When `--test-command` is used, the tool does not attempt to wrap that custom command in Coverlet. In
that mode, mutation sites are treated as covered.

Uncovered sites are reported as:

```text
UNCOVERED path/to/File.cs:42 replace true with false
```

If every discovered site is uncovered, no mutants are executed (and the snapshot still records
`:uncovered` counts and `:sites`).

## Parallel Workers

After a passing baseline, when there are selected covered sites, `mutate4csharp` creates isolated
worker copies of the workspace under:

```text
%TEMP%/mutate4csharp/run-<uuid>/worker-N/
```

Before mutating any source, the tool tests one of these copies unchanged, using the same command,
worker-root working directory, and timeout as a mutant. If the command cannot start, fails, or
times out, the tool reports a worker setup failure on stderr, discards the worker copies, and
exits `2` without classifying mutants or updating snapshots. Once the check passes, a timeout
during a mutant run still counts as a kill.

Each worker:

- owns its own copied workspace tree
- mutates only files inside that private copy
- runs the configured test command inside its own workspace
- restores the mutated file before taking the next job

This avoids collisions in source files, MSBuild `bin/`/`obj/` output, test-result artifacts, and
coverage output.

## Mutation Snapshots & Differential Rules

Instead of modifying `.cs` files, `mutate4csharp` writes one EDN snapshot per dotted enclosing type
namespace (with generic arity stripped, for example `Demo.Models.Order` or `Demo.Models.Order.Line`)
to:

```text
.metrics/mutate/<namespace>.edn
```

Snapshot reads, writes, and cleanup reject symbolic links and other reparse points in `.metrics/mutate`
or its contents with exit `2`; the tool does not follow them or modify their targets.

Each snapshot contains `:version 1`, `:tested-at`, `:source`, `:namespace`, `:outcomes`, and
`:forms`:

- **Forms**: `{:id "defn/<ClrName>" :kind "defn"|"defn-" :file "..." :line N :end-line N :hash "..." :killed N :survived N :uncovered N :sites N}`.
  Public members use `defn/<ClrName>` (`:kind "defn"`); all other visibilities use `defn-/<ClrName>`
  (`:kind "defn-"`). Member names use CLR names matching `crap4csharp` (`.ctor`, `.cctor`,
  `Finalize`, `get_*`/`set_*`/`add_*`/`remove_*`, `Item` or `[IndexerName]`, `op_*`). Lambdas and
  local functions fold into the enclosing member form; field/event-field initializers emit forms when
  they carry mutation sites; bodied callable/accessor forms with zero sites still emit with `:sites 0`.
- **Outcomes**: `:outcomes` maps compact JSON-array site keys
  `["<file>","<namespace>","<formId>",<start>,<end>,"<original>","<replacement>"]` to `:killed`
  (including timeouts) or `:survived`. Uncovered sites have no `:outcomes` entry and count in
  `:uncovered` / `:sites`.
- **When snapshots are written**: snapshots are written after runs that classify or execute mutants,
  including clean runs (exit `0`) and runs with survivors (exit `3`). Nothing is written on `--scan`,
  usage errors (exit `1`), or baseline, project-resolution, or unchanged-worker setup failures
  (exit `2`). Existing snapshots remain unchanged on these failures.
- **Merge & cleanup**: writing a snapshot replaces only the analyzed file's forms and outcomes,
  preserving entries from other files in shared namespaces (such as partial types). Runs with
  `--lines` preserve forms and outcomes outside the selected lines. Empty snapshots are removed.

### Differential Selection Rules

- **Default / `--since-last-run`**: read existing `.metrics/mutate/*.edn` snapshots and skip sites
  whose form hash is unchanged and whose recorded outcome is `:killed`. Sites in new or changed-hash
  forms, previously `:survived` sites, and previously uncovered/unclassified sites execute.
- **`--mutate-all`**: ignore snapshots and run all covered sites.
- **`--lines` (without `--since-last-run`)**: run covered sites on the requested lines regardless of
  snapshots while preserving snapshot entries outside those lines.
- **`--update-manifest`**: refresh form records and hashes in `.metrics/mutate/*.edn` without running
  tests, carrying forward outcomes only for forms whose hash is unchanged.

### Migration Note (Removed Embedded Manifest)

Earlier versions of `mutate4csharp` appended a `/* mutate4csharp-manifest ... */` comment directly to
the end of `.cs` source files. That writer has been **removed**:

- Source files are never modified on disk; clean runs leave target `.cs` files byte-identical.
- Any legacy `/* mutate4csharp-manifest ... */` footer remaining in a source file is stripped in memory
  during analysis (so offsets and form hashes are unaffected) and left untouched on disk. You may
  safely delete legacy manifest comments from your source files at your convenience.
- Differential state now lives under `.metrics/mutate/<namespace>.edn`. Run `mutate4csharp <file.cs>
  --update-manifest` (or a normal run) to seed snapshots for existing files.

## Scan Mode

`--scan` prints a lightweight differential inventory for a single file. It does not:

- run the baseline tests
- generate coverage
- run any mutants
- create or modify `.metrics/mutate/*.edn` snapshots or source files

Instead it prints the discovered mutation sites in source order and, when snapshots exist for the
file, prefixes sites in new or changed forms with `*`.

Typical scan output looks like this:

```text
Scan: 2 mutation sites in src/Demo/Flag.cs
* src/Demo/Flag.cs:5 replace true with false
  src/Demo/Flag.cs:9 replace == with !=
* indicates a scope that differs from the embedded manifest.
```

## Module & Test Resolution

`mutate4csharp` resolves which tests to run for a target file by convention:

- The **owning project** is the nearest `.csproj` above the target `.cs` file; its file name without
  extension is `<Project>`.
- The **test project** is `<Project>.Tests.csproj` or `<Project>.UnitTests.csproj` whose project
  references (transitively) include `<Project>.csproj`. Only that project's tests are run.
- If no such test project (or no owning `.csproj`) is found, `mutate4csharp` **fails fast with exit
  `2`** before running the baseline.
- Only **unit tests** run: a test counts as a unit test if its `[Trait("type", …)]` is `UnitTests`,
  `Unit`, or absent; tests marked `[Trait("type", "IntegrationTests")]` are excluded.

## Test Tags

The default test command is:

```text
dotnet test <Project>.Tests.csproj --collect:"XPlat Code Coverage" --filter "type!=IntegrationTests&Category!=no-mutate"
```

- `type!=IntegrationTests` keeps unit tests (`type` = `UnitTests`, `Unit`, or untagged) and excludes
  integration tests.
- `Category!=no-mutate` excludes xUnit tests tagged `[Trait("Category", "no-mutate")]` — useful for
  tests that invoke mutation tools directly, recursively start `dotnet`/coverage, or are too
  expensive to run in every mutant cycle.

Use `--test-command` to override the whole command with a different test-selection strategy.

## Current Mutation Set

The tool currently mutates:

- boolean literals: `true` <-> `false`
- equality and comparison: `==`, `!=`, `<`, `<=`, `>`, `>=`
- arithmetic: `+` <-> `-`, `*` <-> `/` (`+` is numeric-only)
- conditional boolean operators: `&&` <-> `||`
- unary operators: `!expr` -> `expr`, `-expr` -> `expr`
- integer constants: `0` <-> `1`
- reference-valued rvalues: replace with `null` (including value-returning expression-bodied members)

Mutation discovery is AST-based, so comments, string literals, char literals, and generic angle
brackets are not treated as mutation sites.

## Output

Typical output looks like this:

```text
Baseline tests passed in 4666 ms.
Total mutation sites: 12
Covered mutation sites: 3
Uncovered mutation sites: 1
Changed mutation sites: 2
Manifest exists: true
Module hash changed: true
Differential surface area: 1
Manifest-violating surface area: 1
WARNING: Found 72 mutations. Consider splitting this module.
KILLED src/Demo/Flag.cs:5 replace true with false (4686 ms)
UNCOVERED src/Demo/Flag.cs:12 replace == with !=
Coverage: 1 uncovered sites skipped.
Summary: 1 killed, 0 survived, 1 total.
```

The differential diagnostics block is printed before worker execution. It reports:

- total mutation sites discovered in the file
- covered mutation sites selected for execution
- uncovered mutation sites skipped by coverage
- changed mutation sites selected by differential analysis
- whether prior snapshot state exists (`Manifest exists`)
- whether any form was added, changed, or removed (`Module hash changed`)
- differential surface area (sites in new forms)
- manifest-violating surface area (sites in forms whose hash changed)

Exit codes:

- `0`: all executed mutants were killed, or there were no covered/selected sites to run (also `--scan`, `--update-manifest`, `--help`)
- `1`: command-line usage error
- `2`: baseline tests failed, no owning/test project resolved, baseline executed zero unit tests,
  the coverage output path is unsafe, or the unchanged-worker check failed
- `3`: at least one mutant survived (snapshots are still written)

## Build

From the repository root:

```bash
dotnet build mutate4csharp.sln --configuration Debug
dotnet test mutate4csharp.sln --configuration Debug
```

`dotnet test mutate4csharp.sln --configuration Debug --filter "type!=IntegrationTests"` runs the fast
unit suite; the end-to-end acceptance tests that exercise real `dotnet test` and Coverlet coverage
against temporary sample projects are tagged `[Trait("type", "IntegrationTests")]` and run with the
full `dotnet test mutate4csharp.sln` invocation.

## Workflow Recommendation

If you have a batch of mutation runs to execute in the same project, let the first run generate fresh
coverage and then use `--reuse-coverage` for the remaining runs.

```bash
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/First.cs
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Second.cs --reuse-coverage
dotnet run --project src/Mutate4CSharp -c Debug -- src/Demo/Third.cs --reuse-coverage
```
