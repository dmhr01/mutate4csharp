<!-- ff-assisted -->
# Component Inventory

## Application Packages

- `Mutate4CSharp` - .NET executable project in `src/Mutate4CSharp`; contains the application entry point and 10 feature modules.

## Infrastructure Packages

- N/A — no separate infrastructure project/package is listed in the solution or the targeted project manifests.

## Shared Packages

- N/A — no separate shared library project is listed in the solution; shared build settings are supplied by MSBuild targets files.

## Test Packages

- `Mutate4CSharp.Tests` - Test project in `tests/Mutate4CSharp.Tests`, referencing the application project; contains unit and integration test files.

## Inventory by Component Type

| Component type | Count | Notes |
|----------------|-------|-------|
| Solution projects | 2 | One application project and one test project, as listed in `_recon.md`. |
| Application source modules | 10 | Immediate directories under `src/Mutate4CSharp`, excluding generated `bin` and `obj`. |
| Test projects | 1 | `tests/Mutate4CSharp.Tests/`. |

Application source modules:

| Module | Responsibility indicated by its contents |
|--------|---------------------------------------------|
| `Analysis` | Roslyn parsing, mutation scanning, scope tracking, and mutation catalog construction. |
| `Cli` | Argument parsing, validation, request handling, and usage text. |
| `Coverage` | Coverage collection, Cobertura line parsing, and test-count reading. |
| `Engine` | Mutation execution, worker pooling, and workspace management. |
| `Exec` | Execution planning, orchestration, and outcome writing. |
| `Manifest` | Manifest boundary, parsing, encoding, hashing, and serialization. |
| `Model` | Domain data types for mutations, coverage, manifests, runs, and results. |
| `Project` | Project layout detection, source-file discovery, and module resolution. |
| `Report` | Progress reporting and report formatting. |
| `Selection` | Changed-scope and coverage-based mutation selection and filtering. |

## Totals

| Type | Count |
|------|-------|
| Application | 1 |
| Infrastructure | 0 |
| Shared | 0 |
| Test | 1 |
| **Total** | **2** |