<!-- ff-assisted -->

# Test Coverage Analysis

> Inventory counts below are reused from `reverse-engineering/_recon.md`. No coverage report was available in the scoped evidence, so percentages are not inferred from test-file presence.

## Coverage Summary

| Metric | Value | Source |
|--------|-------|--------|
| Line coverage | Unknown (no measured report inspected) | `.github/workflows/ci.yml` collects Cobertura during the unit lane and uploads matching artifacts; no report result or percentage was supplied. |
| Branch coverage | Unknown (no measured report inspected) | No branch-coverage result was supplied; test files are not a substitute for a measurement. |
| Function coverage | Unknown (no measured report inspected) | No function-coverage result was supplied; test files are not a substitute for a measurement. |

## Test Pyramid

| Level | Count | Status |
|-------|-------|--------|
| Unit | Not separately enumerated; 42 test C# files total | Broad named unit-test coverage is visible across CLI, analysis, coverage, engine, execution, manifest, model, project, and report concerns. Exact case count is not recorded in recon. |
| Integration | 5 direct files under `tests/Mutate4CSharp.Tests/Integration/` (recon count; includes support files) | Three integration test classes are present; real `dotnet`/Coverlet and worker execution paths are exercised. |
| E2E | One named whole-tool acceptance suite; case count not recorded | `MainAcceptanceTests.cs` starts the built application against generated sample projects and asserts CLI output and exit behavior. |

```mermaid
graph TD
    E2E["E2E · 1 named acceptance suite"] --> INT["Integration · 5 directory files"]
    INT --> UNIT["Unit · 42 test C# files total; unit split not recorded"]
```

> This is a broad unit-test base with narrower real-process integration and whole-tool acceptance coverage. The exact test-case pyramid cannot be quantified from recon; the integration directory count includes support files, so it is not a test-case count.

## Coverage by Area

| Area / module | Tests present | Coverage | Risk if untested |
|---------------|---------------|----------|------------------|
| CLI and argument handling | Yes — `CliApplicationTests.cs`, `CliArgumentsParserTests.cs`, `ProgramTests.cs`, and acceptance tests | Qualitative evidence only; no percentage measured | High — argument and exit-contract regressions affect every invocation. |
| Analysis, mutation catalog, and selection | Yes — `MutationCatalogTests.cs`, `DifferentialSelectorTests.cs`, `MutationScopeTaxonomyTests.cs`, and related tests | Qualitative evidence only; no percentage measured | High — missed or incorrect mutation sites undermine tool results. |
| Coverage collection and Cobertura parsing | Yes — `CoverageRunnerTests.cs`, `CoberturaLineCoverageParserTests.cs`, `CoverageRunnerIntegrationTests.cs` | Unit and live-adapter paths are exercised; overall percentage unknown | High — incorrect hit mapping can cause mutants to be skipped or run incorrectly. |
| Project resolution and process execution | Yes — `ModuleResolverTests.cs`, `ProcessCommandExecutorTests.cs`, `ProcessTestCommandExecutorTests.cs`, plus worker integration tests | Qualitative evidence only; no percentage measured | High — wrong project/cwd selection can invalidate baseline and mutation results. |
| Mutation workers and workspace isolation | Yes — `IsolatedMutationWorkerTests.cs`, `WorkerWorkspacesTests.cs`, `WorkerMutationExecutorIntegrationTests.cs` | Covered and uncovered mutation outcomes and worker-copy scoping are exercised; overall percentage unknown | High — testing the original instead of mutated copy could create false survivors. |
| Manifest, report, and scan output | Yes — manifest, report, and scan test files are present, including `ManifestSupportTests.cs`, `ReportFormatterTests.cs`, and `ScanReportFormatterTests.cs` | Qualitative evidence only; no percentage measured | Medium — persisted metadata or output regressions can mislead users or break downstream processing. |

## Coverage Gaps

- Measured line, branch, and function percentages are unknown — CI is configured to produce unit-lane Cobertura output, but no report contents or published percentage were among the evidence — prevents identifying quantitatively under-tested code.
- The unit versus integration test-case split is not recorded in recon — 42 test C# files and 5 integration-directory files are recorded, but those are file counts, not case counts — limits test-pyramid comparisons.
- Integration-lane coverage is not collected by the shown workflow — integration tests run separately without `--collect:"XPlat Code Coverage"`, and upload targets only `coverage/**` — limits coverage visibility for real-process paths.
- Test file names and representative tests demonstrate focused domain coverage, but do not establish completeness for every branch or error path — no measured report was inspected — risk is highest in mutation semantics, process control, and coverage reconciliation.

## Business Flow Coverage

| Flow | Covered | Risk |
|------|---------|------|
| Resolve target source and owning production/test projects | Yes — unit resolver tests and acceptance tests for missing project/test inputs | Medium |
| Run baseline tests and reject failed or zero-test baselines | Yes — `MainAcceptanceTests.cs` exercises failing baseline and zero-unit-test behavior | High |
| Collect coverage and reconcile covered/uncovered lines | Yes — parser/runner unit tests and live Coverlet integration test | High |
| Mutate a worker copy, run scoped tests, and classify killed/survived outcomes | Yes — `WorkerMutationExecutorIntegrationTests.cs` tests both outcomes and project scoping | High |
| Render deterministic reports and return documented CLI exit outcomes | Yes — acceptance tests assert report text, ordering, stdout/stderr, and exit codes | High |
| Update manifest and scan/report paths | Yes — manifest, scan, and report unit tests; acceptance tests verify manifest stamping | Medium |

## Recommended Testing Strategy

| Phase | Focus | Rationale |
|-------|-------|-----------|
| 1 | Publish and review Cobertura measurements from CI before choosing a threshold. | A collector is configured, but no measured values were available in the scoped evidence; a threshold should be based on observed baseline data. |
| 2 | Decide whether to collect integration-lane coverage separately. | The live coverage, worker, and whole-tool paths are valuable but are outside the current unit-lane coverage artifact. |
| 3 | Preserve focused tests for mutation semantics, project scoping, error/exit behavior, and report determinism as features evolve. | Existing integration and unit tests target high-impact false-result and CLI-contract risks; the exact coverage percentage remains unknown. |