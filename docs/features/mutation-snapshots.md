# Feature: Per-Namespace Mutation Snapshots & Differential Pipeline
**Branch:** vibe/mutation-snapshots
**Status:** Complete

## Requirements

Replace `mutate4csharp`'s embedded source-file differential manifest (`/* mutate4csharp-manifest ... */`)
with `.metrics/mutate/<namespace>.edn` snapshot files aligned to Python `mutator`'s schema so the
shared Clojure `uml-viewer` can render C# mutation metrics uniformly alongside CRAP and DRY metrics:

1. **Scope-to-form mapping & CLR naming:** map C# member declarations onto EDN forms keyed by
   `defn/<ClrName>` (`public`) or `defn-/<ClrName>` (all other visibilities), using CLR names
   (`.ctor`, `.cctor`, `Finalize`, `get_*`/`set_*`/`add_*`/`remove_*`, `op_*`, `this[]` -> `Item` or
   `[IndexerName]`), dotted enclosing type namespaces without generic arity, folded lambdas and local
   functions, and field/event-field initializers emitted as forms when they contain mutation sites.
   Bodied callable/accessor forms with zero mutation sites still emit with `:sites 0`.
2. **Stable site identity & outcomes:** format outcome keys as compact JSON arrays
   `["<file>","<namespace>","<formId>",<start>,<end>,"<original>","<replacement>"]` (workspace-root
   relative `/` file path, 0-based LF character offsets, unescaped operators). Record `:killed`
   (including timeouts) and `:survived` per site; omit uncovered sites from `:outcomes` while counting
   them in `:uncovered` / `:sites`.
3. **EDN snapshot writer & safety:** emit `.metrics/mutate/<namespace>.edn` (UTF-8, LF, exact key
   order and sorting), rejecting unsafe namespace strings (`..`, `/`, `\`, `:`, empty segments,
   traversal).
4. **Merge semantics & partial types:** replace only the analyzed file's forms and outcomes per
   namespace, preserving other files' data in shared partial-type namespaces, honoring `--lines` by
   preserving out-of-range forms/outcomes, and deleting empty snapshot files.
5. **Snapshot-based per-site differential selection:** skip unchanged `:killed` sites, re-run new,
   changed, previously `:survived`, and unclassified sites; keep `--mutate-all` (ignore snapshots)
   and `--since-last-run` / default behavior per spec.
6. **CLI modes & manifest writer removal:** rework `--scan` (mark changed/new forms with `*`, write
   nothing) and `--update-manifest` (refresh hashes and carry forward outcomes only for unchanged
   hashes without running tests); remove embedded manifest writing while stripping legacy comments in
   memory and leaving source files byte-identical on disk; write snapshots on exit `0` and `3` and
   nothing on `--scan` or failed baselines; update `README.md`.

## Design Options (Ox)

### O1 — Per-form Roslyn ownership + explicit pure EDN codec + snapshot store — **chosen**
- Track owning CLR form metadata (`AnalyzedForm`) alongside existing `MutationScope` tracking in a
  single `AstScopeTracker`/`AstMutationScanner` walk; implement a dedicated RFC-8259 site-identity
  formatter, hand-rolled EDN serializer/parser (no new runtime NuGet dependencies), pure
  `SnapshotBuilder`, and `SnapshotStore`.
- Pros: preserves existing `MutationScope` semantic hashes byte-for-byte (verified against the shared
  contract fixture), keeps Roslyn as the sole runtime dependency (preserving `packages.lock.json`),
  cleanly supports overloaded methods sharing `(namespace, form_id)` with distinct hashes, and keeps
  file parsing/writing deterministic across LF/CRLF platforms.
- Cons: owns a small (~200-line) EDN parser/serializer.

### O2 — Add a third-party EDN NuGet package — **rejected**
- Violates the locked zero-extra-runtime-dependency decision and cannot guarantee single-line key
  ordering or compact JSON outcome string formatting without post-processing.

**Recommended: O1 — zero new dependencies, exact fixture parity, and clean overload handling.**

## Slices (Sx)

| Slice | Outcome | Depends on |
|-------|---------|------------|
| S1 | Documentation, approved departures in `docs/decisions.md`, contract fixture copied | - |
| S2 | Scope-to-form mapping & CLR naming (`AnalyzedForm`), stable site identity (`SiteIdentity`), EDN codec & `SnapshotStore` with merge/`--lines`/empty-cleanup | S1 |
| S3 | Snapshot-based differential selection, `--scan`, `--update-manifest`, manifest writer removal, `CliExecution`/`ExecutionOutcomeWriter` exit `0`/`3` wiring | S2 |
| S4 | Integration acceptance tests (including byte-for-byte contract fixture match) & `README.md` update | S3 |

## Tasks (Tx)

| # | Slice | Task | Status | Commit |
|---|-------|------|--------|--------|
| 4.1 | S1 | Document snapshot architecture & approved departures; copy fixture | Done | - |
| 4.2 | S2 | Implement scope-to-form mapping & CLR form naming | Done | - |
| 4.3 | S2 | Implement stable site identity strings & per-site outcome recording | Done | - |
| 4.4 | S2 | Implement EDN snapshot schema, writer, & unsafe namespace checks | Done | - |
| 4.5 | S2 | Implement multi-file merge, `--lines` preservation, & empty snapshot removal | Done | - |
| 4.6 | S3 | Implement snapshot-based per-site differential selection | Done | - |
| 4.7 | S3 | Rework `--scan` & `--update-manifest` against snapshots | Done | - |
| 4.8 | S3 | Remove embedded manifest writer; keep legacy comment stripping | Done | - |
| 4.9 | S3-S4 | Write snapshots on exit `0` & `3`; verify contract fixture end-to-end | Done | - |
| 4.10 | S4 | Update `README.md` (snapshots, differential rules, migration note) & run full suite | Done | - |

## Risks (Rx)

- R1: CRLF vs LF character offsets — mitigated by keeping the contract fixture LF-pinned via
  `.gitattributes` and always using Roslyn's exact `TextSpan` offsets on the analyzed text.
- R2: Overloaded C# methods share `defn/<Name>` in the same type — mitigated by keying form-to-site
  ownership on unique declaration keys (`FormKey`) and matching prior forms by `(file, namespace, id, hash)`.
- R3: `System.Text.Json` default escaping turns `<`, `>`, `&` into `\u003C` etc. — mitigated by an
  explicit RFC-8259 JSON string formatter in `SiteIdentity`.

## Assumptions (Ax)

- A1: Existing `MutationScopeFactory` SHA-256 over `node.ToString()` defines form hashes (confirmed
  against `contract-fixtures/csharp-sample/expected/mutate/*.edn`).
- A2: `.NET` release-mode analyzer compliance (`latest-all`, StyleCop, no `internal`) continues to be
  enforced across all new/edited code.

## Deferrals (Dx)

- D1: Whole-project multi-file orchestration remains out of scope (`mutate4csharp` continues to accept
  a single `.cs` file per invocation while `.metrics/mutate/<namespace>.edn` merges cleanly across runs).

## Notes & Decisions

See `docs/decisions.md` entries DD6–DD8 for approved architectural departures from the original
`mutate4java` embedded-manifest behavior.
