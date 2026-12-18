# Test Coverage Analysis

> Recon records 42 C# test source files in total and 5 direct files under `tests/Mutate4CSharp.Tests/Integration/`. These are source-file counts, not test-case counts. No executed coverage report was included in the routed evidence.

## Coverage Summary

| Metric | Value | Source |
|--------|-------|--------|
| Line coverage | Unknown | CI configures Coverlet/Cobertura collection for the unit lane, but no report or percentage was available in recon. |
| Branch coverage | Unknown | No executed coverage report was available; test presence does not establish branch coverage. |
| Function coverage | Unknown | No executed coverage report was available; test presence does not establish function coverage. |

Coverage instrumentation is configured, but coverage values below are not inferred from test presence. The CI integration lane does not pass a coverage collector; only the unit lane collects and uploads `coverage.cobertura.xml`.

## Test Pyramid

| Level | Count | Status |
|-------|-------|--------|
| Unit | Not recorded by case count; recon records 42 C# test source files total across the test tree. | Focused unit tests are present; execution/coverage health is not measurable from the routed evidence. |
| Integration | Not recorded by case count; recon records 5 direct files in `Integration/`, including test support files. | Real-process, coverage, worker, and CLI acceptance scenarios are present; CI runs this lane separately. |
| E2E | No separate count recorded; the black-box acceptance suite is classified under Integration. | Present within the integration suite; no separate E2E lane is evidenced. |

```mermaid
graph TD
    E2E["E2E · no separate count recorded"] --> INT["Integration · case count not recorded"]
    INT --> UNIT["Unit · case count not recorded"]
```

Test-source organization has a focused unit base and a separate integration suite, but the healthy pyramid shape cannot be confirmed quantitatively because case counts and executed coverage are not recorded. The integration directory includes two support files, so its five-file recon count is not an integration-test count.

## Coverage by Area

| Area / module | Tests present | Coverage | Risk if untested |
|---------------|---------------|----------|------------------|
| CLI and report contract | Yes — CLI/report unit test files and `Integration/MainAcceptanceTests.cs` are present. | Unknown — no measured report reviewed. | Not rated — no impact scale or measured gap evidence in recon. |
| Coverage ingestion and reconciliation | Yes — parser/runner unit tests and `Integration/CoverageRunnerIntegrationTests.cs` are present. | Unknown — the integration scenario verifies selected lines, not whole-project coverage. | Not rated — no impact scale or measured gap evidence in recon. |
| Worker isolation and scoped test execution | Yes — worker unit tests and `Integration/WorkerMutationExecutorIntegrationTests.cs` are present. | Unknown — no measured report reviewed. | Not rated — no impact scale or measured gap evidence in recon. |
| Manifest and mutation selection | Yes — manifest/catalog and selection-related unit test files are present in the test inventory. | Unknown — no measured report reviewed. | Not rated — no impact scale or measured gap evidence in recon. |
| Project discovery and process execution | Yes — resolver, source finder, and process executor unit test files are present. | Unknown — no measured report reviewed. | Not rated — no impact scale or measured gap evidence in recon. |

## Coverage Gaps

- Measured line, branch, and function coverage — no executed Cobertura report or percentage was available in recon; retrieve the CI artifact before identifying uncovered production areas.
- Integration-lane coverage — the integration `dotnet test` command does not collect coverage, so its execution is not represented in the configured unit-lane Cobertura artifact.
- Coverage regression detection — the routed CI/build settings show artifact upload but no minimum threshold or trend gate.
- Module-level gaps — test inventory establishes test presence by concern, but without an executed report it does not establish which production paths remain uncovered.

## Business Flow Coverage

| Flow | Covered | Risk |
|------|---------|------|
| Real Coverlet run, Cobertura parsing, and source-path reconciliation | Yes — `Integration/CoverageRunnerIntegrationTests.cs` checks a known-hit line, a known-miss line, and a positive executed-test count. | Not rated — no impact scale or measured gap evidence in recon. |
| Mutation execution against an isolated worker copy | Yes — `Integration/WorkerMutationExecutorIntegrationTests.cs` exercises killed/survived outcomes and scoped test execution. | Not rated — no impact scale or measured gap evidence in recon. |
| CLI acceptance output and exit-code contract | Yes — `Integration/MainAcceptanceTests.cs` documents black-box stdout/stderr and exit-code assertions. | Not rated — no impact scale or measured gap evidence in recon. |

## Recommended Testing Strategy

| Phase | Focus | Rationale |
|-------|-------|-----------|
| 1 | Inspect and retain an executed Cobertura report from CI. | Establishes verified coverage values and makes actual uncovered areas identifiable; no percentages are available in recon. |
| 2 | Compare unit-lane and integration-lane coverage needs, then decide whether to publish a separate integration report. | CI currently collects coverage only for the unit lane, while integration tests exercise real process and adapter paths. |
| 3 | After reviewing a baseline, agree and configure a coverage regression threshold if appropriate. | Avoids inventing a target and makes any future gate evidence-based. |