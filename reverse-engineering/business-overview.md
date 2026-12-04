# Business Overview

<!-- ff-assisted -->

## Business Context Diagram

```mermaid
flowchart LR
    developer[ C# developer ] -->|selects a source file and starts a run| tool[ mutate4csharp ]
    tool -->|analyzes and tests changes against| project[ C# project and its unit tests ]
    project -->|test outcomes and coverage| tool
    tool -->|mutation results and optional manifest update| developer
```

## Business Description

- **Domain**: back-end (.NET/C# developer tooling)
- **Description**: `mutate4csharp` is a developer tool for assessing whether a C# project's unit tests detect small, deliberate changes to a selected source file. It reports mutations that tests detect, fail to detect, or that are not exercised by coverage. Its user value is focused feedback about test effectiveness, with differential runs that can avoid repeating work for unchanged declaration scopes.
- **Key Transactions**:
  - **Inspect a file**: scan one `.cs` file and show the mutation sites without running tests.
  - **Assess test effectiveness**: run the selected project's unit tests and evaluate covered mutations, reporting killed, survived, uncovered, or skipped sites.
  - **Review changes since a prior run**: use the embedded manifest to focus analysis on changed scopes, or explicitly run all covered sites.
  - **Refresh run history**: write or refresh the embedded manifest without executing tests.
  - These are developer workflows; customer, financial, or other business-domain transactions are not evidenced.
- **Business Dictionary**:
  - **Mutation site**: a location in the selected source file where the tool can make a supported change.
  - **Mutant**: a temporary, deliberately changed version of the source used to check whether tests detect that change.
  - **Killed**: the tests detect a mutant, such as by failing or timing out.
  - **Survived**: the tests complete without detecting the mutant; this may indicate an opportunity to strengthen tests.
  - **Uncovered**: coverage indicates that tests did not execute the mutation site's line, so the tool does not run that mutant.
  - **Baseline**: the test run against the unmodified source, used to establish that the project tests are green before mutation runs.
  - **Embedded manifest**: metadata written in a comment at the end of the source file to support comparison with a prior run.
  - **Differential run**: a run that limits mutation work to declaration scopes changed since the embedded manifest.

### Business Context and Unknowns

The evidenced users are developers working with C# projects and unit tests. The evidence does not establish a commercial model, intended organization or industry, deployment/distribution channel, support or service commitments, adoption targets, or ownership of the tool; these remain unknown. The documented scope is one source file per run, not directory-wide or whole-solution mutation.

## Component Business Descriptions

The application has **10 source modules** according to `_recon.md`; the descriptions below translate their documented capabilities and module names into user-facing responsibilities, not separate business products.

### Analysis

- **Purpose**: identify where supported test-effectiveness checks can be performed in the selected file.
- **Responsibilities**: recognize mutation sites and declaration scopes while excluding constructs that are not supported.

### Cli

- **Purpose**: provide the developer's command interface to the tool.
- **Responsibilities**: accept the requested file and run options, validate incompatible choices, and expose scan, manifest, and mutation workflows.

### Coverage

- **Purpose**: focus mutation checks on code exercised by tests.
- **Responsibilities**: interpret line coverage and identify mutation sites that are uncovered.

### Engine

- **Purpose**: carry out the selected developer workflow and produce its outcome.
- **Responsibilities**: coordinate the baseline, selection of mutations, execution, result handling, and manifest updates.

### Exec

- **Purpose**: run the project's tests for the baseline and individual mutants.
- **Responsibilities**: invoke test commands and isolate parallel work so concurrent mutations do not interfere with one another.

### Manifest

- **Purpose**: retain the file's prior-run comparison information in the source file.
- **Responsibilities**: read, validate, and write manifest data used to detect changed declaration scopes.

### Model

- **Purpose**: represent information shared across the tool's workflows.
- **Responsibilities**: carry mutation, run, coverage, and manifest data between capabilities.

### Project

- **Purpose**: associate the selected file with the project and unit tests needed for a meaningful run.
- **Responsibilities**: locate the owning project and its corresponding test project; fail fast when the required project or tests cannot be resolved.

### Report

- **Purpose**: communicate mutation outcomes to the developer.
- **Responsibilities**: format scan and run results, including killed, survived, uncovered, and skipped mutations.

### Selection

- **Purpose**: determine which supported mutation checks are included in a run.
- **Responsibilities**: apply line restrictions, coverage eligibility, and differential scope selection.