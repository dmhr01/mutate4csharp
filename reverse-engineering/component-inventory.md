<!-- ff-assisted -->
# Component Inventory

> Counts are from `_recon.md` and distinguish solution projects (logical components) from source modules and files.

## Application Packages

- `Mutate4CSharp` - Production executable project in `src/Mutate4CSharp/`, targeting `net8.0`.

## Infrastructure Packages

- N/A - No infrastructure-as-code or deployment project is identified in the solution inventory.

## Shared Packages

- N/A - The solution inventory contains no separate shared library project. Shared MSBuild targets are configuration files, not solution components.

## Test Packages

- `Mutate4CSharp.Tests` - Test project in `tests/Mutate4CSharp.Tests/`; references the production project and contains unit and integration test sources.

## Inventory by Component Type

| Component type | Count | Notes |
|----------------|-------|-------|
| Solution projects (logical components) | 2 | One production project and one test project, as counted in `_recon.md`. |
| Production source modules | 10 | Immediate source subdirectories under `src/Mutate4CSharp/`: Analysis, Cli, Coverage, Engine, Exec, Manifest, Model, Project, Report, Selection. These are reported separately and are not additional solution projects. |
| Test C# source files | 42 | Files under `tests/`, excluding generated directories; file count, not component count. |

## Totals

| Type | Count |
|------|-------|
| Application | 1 |
| Infrastructure | 0 |
| Shared | 0 |
| Test | 1 |
| **Total** | **2** |
